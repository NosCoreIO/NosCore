//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data;
using Autofac;
using Autofac.Extensions.DependencyInjection;
using FastExpressionCompiler;
using Mapster;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NodaTime;
using NosCore.Core;
using NosCore.Core.Encryption;
using NosCore.Core.Time;
using NosCore.GameObject.Messaging;
using NosCore.Core.Observability;
using NosCore.Core.Services.IdService;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.DataAttributes;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Database;
using NosCore.Database.Entities;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.BlacklistHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Hubs.WarehouseHub;
using NosCore.Algorithm.BazaarFeeService;
using NosCore.Algorithm.FamilyExperienceService;
using NosCore.Algorithm.FamilyUpgradeService;
using NosCore.Algorithm.RarityPointService;
using NosCore.GameObject.InterChannelCommunication.Hubs.FamilyHub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.AuthService;
using NosCore.GameObject.Services.BazaarService;
using NosCore.GameObject.Services.FriendService;
using NosCore.GameObject.Services.MailService;
using NosCore.Shared.Helpers;
using NosCore.Shared.Authentication;
using NosCore.Shared.Configuration;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using NosCore.GameObject.Services.ItemGenerationService;
using Serilog;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.MasterServer
{
    public static class MasterServerBootstrap
    {
        private const string Title = "NosCore - MasterServer";
        private const string ConsoleText = "MASTER SERVER - NosCoreIO";

        public static async Task Main(string[] args)
        {
            await ProcessBoundary.RunAsync<DatabaseNotReadyException>(() => BuildApp(args).RunAsync(), false);
        }

        private static WebApplication BuildApp(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);
            builder.Configuration.AddConfiguration(
                ConfiguratorBuilder.InitializeConfiguration(args, new[] { "logger.yml", "master.yml" }));

            ConsoleHelper.SetTitle(Title);
            Logger.PrintHeader(ConsoleText);

            builder.Host.UseSerilog();
            builder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory());
            builder.Host.ConfigureContainer<ContainerBuilder>(InitializeContainer);

            ConfigureServices(builder);

            var app = builder.Build();
            ConfigurePipeline(app);
            return app;
        }

        private static void ConfigureServices(WebApplicationBuilder builder)
        {
            var services = builder.Services;
            var configuration = builder.Configuration;

            services.AddOptions<MasterConfiguration>().Bind(configuration).ValidateDataAnnotations();
            services.AddOptions<WebApiConfiguration>().Bind(configuration.GetSection(nameof(MasterConfiguration.WebApi))).ValidateDataAnnotations();
            services.AddI18NLogs();

            var masterConfiguration = configuration.Get<MasterConfiguration>()
                ?? throw new InvalidOperationException("The MasterConfiguration section could not be read.");

            services.Configure<KestrelServerOptions>(options => options.ListenAnyIP(masterConfiguration.WebApi.Port));
            DatabaseReadiness.EnsureUpToDate(masterConfiguration.Database.ConnectionString);
            services.AddNosCoreContext(masterConfiguration.Database.ConnectionString);
            services.AddMasterHubs();
            services.AddTransient(static provider => ActivatorUtilities.CreateInstance<AuthHub>(provider));
            services.AddTransient(static provider => ActivatorUtilities.CreateInstance<PubSubHub>(provider));
            services.AddSingleton(static provider => ActivatorUtilities.CreateInstance<ChannelHub>(provider));
            services.AddSingleton<IChannelHub>(static provider => provider.GetRequiredService<ChannelHub>());

            services.RemoveAll<IHttpMessageHandlerBuilderFilter>();
            services.AddLogging(b => b.AddFilter("Microsoft", LogLevel.Warning));
            services.AddNosCoreTelemetry("NosCore.MasterServer", includeAspNetCore: true);

            builder.Host.UseNosCoreWolverine(configuration, InterChannelNode.Master(), opts =>
            {
                opts.Discovery.DisableConventionalDiscovery();
                opts.IncludeMasterHubReceivers();
                opts.Discovery.IncludeType<AuthHub>();
                opts.Discovery.IncludeType<ChannelHub>();
                opts.Discovery.IncludeType<PubSubHub>();
            });

            services.AddHealthChecks().AddDbContextCheck<NosCoreContext>("database");

            services.AddHostedService<MasterServer>();
            services.AddHostedService<ChannelPresenceMonitor>();
            services.AddHostedService<BazaarExpiryMonitor>();
            TypeAdapterConfig.GlobalSettings.ForDestinationType<IStaticDto>()
                .IgnoreMember((member, side) => typeof(I18NString).IsAssignableFrom(member.Type));
            TypeAdapterConfig.GlobalSettings.EnableJsonMapping();
            TypeAdapterConfig.GlobalSettings.Compiler = exp => exp.CompileFast();
        }

        private static void InitializeContainer(ContainerBuilder containerBuilder)
        {
            containerBuilder.RegisterType<MasterClientList>().SingleInstance();
            containerBuilder.RegisterHasher();
            containerBuilder.Register(c =>
            {
                var configuration = c.Resolve<IOptions<MasterConfiguration>>();
                return new Channel
                {
                    Host = "",
                    MasterCommunication = configuration.Value.WebApi,
                    ClientName = "Master Server",
                    ClientType = ServerType.MasterServer,
                };
            });
            containerBuilder.RegisterType<NosCoreContext>().As<DbContext>();
            containerBuilder.Register(c => new DaoTransactionScope(c.Resolve<Func<DbContext>>()))
                .As<IDaoTransactionScope>().SingleInstance();
            containerBuilder.Register<IIdService<ChannelInfo>>(_ => new IdService<ChannelInfo>(1)).SingleInstance();
            containerBuilder.RegisterInstance(TimeProvider.System).As<TimeProvider>();
            containerBuilder.Register(c => new TimeProviderClock(c.Resolve<TimeProvider>())).As<IClock>().SingleInstance();

            containerBuilder.RegisterType<BazaarRegistry>().As<IBazaarRegistry>().SingleInstance();
            containerBuilder.RegisterType<FriendRequestRegistry>().As<IFriendRequestRegistry>().SingleInstance();
            containerBuilder.RegisterType<ParcelRegistry>().As<IParcelRegistry>().SingleInstance();
            containerBuilder.RegisterType<ItemCatalog>().As<IItemCatalog>().SingleInstance();

            containerBuilder.RegisterAssemblyTypes(typeof(ChannelHub).Assembly)
                .Where(t => t.Name.EndsWith("Hub") && t.Name != nameof(ChannelHub))
                .AsSelf()
                .AsImplementedInterfaces();
            containerBuilder.RegisterAssemblyTypes(typeof(BazaarService).Assembly)
                .Where(t => t.Name.EndsWith("Service") && t != typeof(AuthCodeService))
                .AsImplementedInterfaces();
            // AuthCodeService must be a singleton so the auth-code dictionary is
            // shared across hub method calls; registering it AFTER the assembly
            // scan (or equivalently excluding it from the scan above) keeps the
            // singleton lifetime from being overridden by the default-lifetime
            // scan.
            containerBuilder.RegisterType<AuthCodeService>().As<IAuthCodeService>().SingleInstance();
            containerBuilder.RegisterType<FamilyUpgradeService>().As<IFamilyUpgradeService>().SingleInstance();
            containerBuilder.RegisterType<FamilyExperienceService>().As<IFamilyExperienceService>().SingleInstance();
            containerBuilder.RegisterType<RarityPointService>().As<IRarityPointService>().SingleInstance();
            containerBuilder.RegisterType<BazaarFeeService>().As<IBazaarFeeService>().SingleInstance();
            containerBuilder.RegisterType<RandomProvider>().As<IRandomProvider>().SingleInstance();

            RegisterDto(containerBuilder);
        }

        private static void RegisterDto(ContainerBuilder containerBuilder)
        {
            containerBuilder.Register(c => c.Resolve<IEnumerable<IDao<IDto>>>().OfType<IDao<II18NDto>>().ToDictionary(
                    x => x.GetType().GetGenericArguments()[1], y => y.LoadAll().GroupBy(x => x.Key ?? "")
                        .ToDictionary(x => x.Key,
                            x => x.ToList().ToDictionary(o => o.RegionType, o => o))))
                .AsImplementedInterfaces()
                .SingleInstance()
                .AutoActivate();

            var registerDatabaseObject = typeof(MasterServerBootstrap).GetMethod(nameof(RegisterDatabaseObject));
            foreach (var mapping in Database.Hosting.PersistenceModule.DiscoverDaoMappings())
            {
                registerDatabaseObject?.MakeGenericMethod(mapping.DtoType, mapping.DbType, mapping.PkType)
                    .Invoke(null, new object?[] { containerBuilder });
            }

            containerBuilder.RegisterType<Dao<ItemInstance, IItemInstanceDto?, Guid>>().As<IDao<IItemInstanceDto?, Guid>>().SingleInstance();

            containerBuilder.Register(c =>
            {
                var dic = c.Resolve<IDictionary<Type, Dictionary<string, Dictionary<RegionType, II18NDto>>>>();
                var items = c.Resolve<IDao<ItemDto, short>>().LoadAll().ToList();
                var props = StaticDtoExtension.GetI18NProperties(typeof(ItemDto));

                var regions = Enum.GetValues(typeof(RegionType));
                var accessors = MemberAccessor.For(typeof(ItemDto));
                Parallel.ForEach(items, s => s.InjectI18N(props, dic, regions, accessors));
                var staticMetaDataAttribute = typeof(ItemDto).GetCustomAttribute<StaticMetaDataAttribute>();
                if ((items.Count != 0) || (staticMetaDataAttribute == null) ||
                    (staticMetaDataAttribute.EmptyMessage == LogLanguageKey.UNKNOWN))
                {
                    if ((items.Count != 0) && (staticMetaDataAttribute != null))
                    {
                        c.Resolve<ILoggerFactory>().CreateLogger(nameof(MasterServerBootstrap)).LogInformation(c.Resolve<ILogLanguageLocalizer<LogLanguageKey>>()[staticMetaDataAttribute.LoadedMessage],
                            items.Count);
                    }
                }
                else
                {
                    c.Resolve<ILoggerFactory>().CreateLogger(nameof(MasterServerBootstrap))
                        .LogError(c.Resolve<ILogLanguageLocalizer<LogLanguageKey>>()[staticMetaDataAttribute.EmptyMessage]);
                }

                return items;
            })
                .As<List<ItemDto>>()
                .SingleInstance()
                .AutoActivate();

            containerBuilder.Register(c => c.Resolve<IDao<FamilyQuestDto, short>>().LoadAll().ToList())
                .As<List<FamilyQuestDto>>()
                .SingleInstance();
        }

        public static void RegisterDatabaseObject<TDto, TDb, TPk>(ContainerBuilder containerBuilder) where TDb : class where TPk : struct
        {
            containerBuilder.RegisterType<Dao<TDb, TDto, TPk>>().As<IDao<TDto, TPk>>().As<IDao<IDto>>().SingleInstance();
        }

        private static void ConfigurePipeline(WebApplication app)
        {
            app.UseRouting();
            CultureInfo.DefaultThreadCurrentCulture = new(app.Services.GetRequiredService<IOptions<MasterConfiguration>>().Value.Language.ToString());

            app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
            app.MapHealthChecks("/health/ready");
        }
    }
}
