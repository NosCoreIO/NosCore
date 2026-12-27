//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Autofac;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.DataAttributes;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Database.Entities;
using NosCore.Database.Mapping;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using DaoLocalizedResources = NosCore.Dao.Resource.LocalizedResources;
using DaoLogLanguageKey = NosCore.Dao.Resource.LogLanguageKey;

namespace NosCore.Database.Hosting;

public sealed class PersistenceModule : Autofac.Module
{
    // The static lists loaded with their translations at startup; the others stay behind their DAO.
    public Func<Type, bool> LoadsStaticList { get; init; } = static _ => true;

    // For the parser, which brings the schema up to date instead of refusing an old one.
    public bool MigratesOnStart { get; init; }

    protected override void Load(ContainerBuilder builder)
    {
        // Every DAO call takes a context of its own and disposes it, so the container must not keep
        // a reference to each one until it is itself disposed.
        builder.RegisterType<NosCoreContext>().As<DbContext>().ExternallyOwned();
        if (MigratesOnStart)
        {
            builder.RegisterBuildCallback(scope =>
            {
                using var context = scope.Resolve<DbContext>();
                DatabaseReadiness.EnsureReachable(context.Database);
                context.Database.AdoptSquashedHistory();
                // Migrate() diffs the whole model against the snapshot before it looks at the history,
                // which costs seconds on every start of an up-to-date database.
                if (context.Database.GetPendingMigrations().Any())
                {
                    context.SeparateWarehouseDuplicatesAsync().GetAwaiter().GetResult();
                    context.RenumberCellonOptionsAsync().GetAwaiter().GetResult();
                    context.Database.Migrate();
                }
            });
        }

        // AddI18NLogs only finds the Dao's log keys when its assembly happens to be loaded already.
        builder.RegisterType<LogLanguageLocalizer<DaoLogLanguageKey, DaoLocalizedResources>>()
            .As<ILogLanguageLocalizer<DaoLogLanguageKey>>();
        builder.RegisterInstance(EntityMapper.Instance).AsImplementedInterfaces();
        builder.Register(c =>
            {
                var contextFactory = c.Resolve<Func<DbContext>>();
                return new DaoTransactionScope(contextFactory);
            })
            .As<IDaoTransactionScope>().SingleInstance();

        DaoPairs.Visit(new AutofacRegistration(builder, LoadsStaticList));

        builder.RegisterType<Dao<ItemInstance, IItemInstanceDto?, Guid>>()
            .As<IDao<IItemInstanceDto?, Guid>>().SingleInstance();
    }

    // Mirror the DAO + DbContext registrations into IServiceCollection so frameworks that
    // inspect IServiceCollection at startup (Wolverine code-gen, ASP.NET Core's analyzer,
    // health-check scopes, etc.) can plan handler construction. The runtime IServiceProvider
    // is still backed by Autofac via AutofacServiceProviderFactory, so resolution semantics
    // are unchanged — this is a visibility shim, not a second source of truth.
    // Note: we deliberately do NOT mirror the open IDao<IDto> facet here. PersistenceModule.Load
    // registers each Dao<TDb,TDto,TPk> as both IDao<IDto> and IDao<TDto,TPk> in Autofac. If we
    // mirror the IDao<IDto> facet too, Populate(services) reflows it into Autofac as a SECOND
    // registration, and Resolve<IEnumerable<IDao<IDto>>>().ToDictionary(by DTO type) blows up
    // with "An item with the same key has already been added" when the i18n dictionary is
    // built. Wolverine handlers want typed IDao<TDto,TPk>, not the IDto aggregation, so the
    // typed registration alone is sufficient for code-gen visibility.
    public static void MirrorTo(IServiceCollection services)
    {
        services.AddTransient<DbContext, NosCoreContext>();
        services.AddTransient<ILogLanguageLocalizer<DaoLogLanguageKey>, LogLanguageLocalizer<DaoLogLanguageKey, DaoLocalizedResources>>();
        foreach (var mapperInterface in typeof(EntityMapper).GetInterfaces())
        {
            services.AddSingleton(mapperInterface, EntityMapper.Instance);
        }
        services.AddSingleton<IDaoTransactionScope>(sp =>
            new DaoTransactionScope(() => sp.GetRequiredService<DbContext>()));
        DaoPairs.Visit(new ServiceCollectionMirror(services));

        services.AddSingleton<IDao<IItemInstanceDto?, Guid>, Dao<ItemInstance, IItemInstanceDto?, Guid>>();
    }

    public static void RegisterDatabaseObject<TDto, TDb, TPk>(ContainerBuilder builder, bool isStatic)
        where TDb : class
        where TPk : struct
    {
        builder.RegisterType<Dao<TDb, TDto, TPk>>().As<IDao<IDto>>().As<IDao<TDto, TPk>>().SingleInstance();
        if (!isStatic)
        {
            return;
        }

        var staticMetaDataAttribute = typeof(TDb).GetCustomAttribute<StaticMetaDataAttribute>();
        builder.Register(c =>
        {
            var items = c.Resolve<IDao<TDto, TPk>>().LoadAll().ToList();
            var sources = StaticDtoExtension.GetI18NSources(typeof(TDto));
            if (sources.Count > 0)
            {
                var dic = LoadTranslations(c, sources);
                var regions = Enum.GetValues<RegionType>();
                Parallel.ForEach(items.OfType<ITranslatedDto>(),
                    dto => dto.Translate((source, key) => dic.Translate(source, key, regions)));
            }

            if (items.Count != 0 || staticMetaDataAttribute == null ||
                staticMetaDataAttribute.EmptyMessage == LogLanguageKey.UNKNOWN)
            {
                if (staticMetaDataAttribute != null &&
                    staticMetaDataAttribute.LoadedMessage != LogLanguageKey.UNKNOWN)
                {
                    c.Resolve<ILogger<PersistenceModule>>().LogInformation(
                        c.Resolve<ILogLanguageLocalizer<LogLanguageKey>>()[staticMetaDataAttribute.LoadedMessage],
                        items.Count);
                }
            }
            else
            {
                c.Resolve<ILogger<PersistenceModule>>().LogError(
                    c.Resolve<ILogLanguageLocalizer<LogLanguageKey>>()[staticMetaDataAttribute.EmptyMessage]);
            }

            return items;
        })
            .As<List<TDto>>()
            .SingleInstance()
            .AutoActivate();
    }

    // The translations are copied into each DTO of the list, so the list reads only the tables it
    // takes text from and nothing holds on to them once it is built.
    private static Dictionary<Type, Dictionary<string, Dictionary<RegionType, II18NDto>>> LoadTranslations(
        IComponentContext context, IReadOnlySet<Type> tables)
    {
        return context.Resolve<IEnumerable<IDao<IDto>>>().OfType<IDao<II18NDto>>()
            .Select(dao => (Table: dao.GetType().GetGenericArguments()[1], Dao: dao))
            .Where(source => tables.Contains(source.Table))
            .ToDictionary(source => source.Table, source => source.Dao.LoadAll()
                .GroupBy(translation => translation.Key ?? "")
                .ToDictionary(group => group.Key, group => group.ToDictionary(translation => translation.RegionType, translation => translation)));
    }

    private sealed class AutofacRegistration(ContainerBuilder builder, Func<Type, bool> loadsStaticList) : IDaoPairVisitor
    {
        public void Visit<TDto, TDb, TPk>(bool isStatic)
            where TDb : class
            where TPk : struct => RegisterDatabaseObject<TDto, TDb, TPk>(builder, isStatic && loadsStaticList(typeof(TDto)));
    }

    // The runtime IServiceProvider is Autofac-backed and has the populated static lists;
    // forwarding them here lets Wolverine's planner see the type without duplicating the
    // load-all + i18n-injection logic.
    private sealed class ServiceCollectionMirror(IServiceCollection services) : IDaoPairVisitor
    {
        public void Visit<TDto, TDb, TPk>(bool isStatic)
            where TDb : class
            where TPk : struct
        {
            services.AddSingleton<IDao<TDto, TPk>, Dao<TDb, TDto, TPk>>();
            if (isStatic)
            {
                services.AddSingleton(sp => sp.GetRequiredService<List<TDto>>());
            }
        }
    }
}
