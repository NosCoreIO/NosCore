//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Autofac;
using Autofac.Extensions.DependencyInjection;
using FastExpressionCompiler;
using Mapster;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NodaTime;
using NosCore.Algorithm.ExperienceService;
using NosCore.Core;
using NosCore.Core.Configuration;
using NosCore.Core.Time;
using NosCore.Core.Encryption;
using NosCore.Core.I18N;
using NosCore.Core.Observability;
using NosCore.Core.Services.IdService;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data;
using NosCore.Data.DataAttributes;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Resource;
using NosCore.Database;
using NosCore.Database.Entities;
using NosCore.Database.Entities.Base;
using NosCore.Database.Hosting;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Hosting.Modules;
using NosCore.GameObject.Infastructure;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.ScheduledJobs;
using NosCore.Instances.Abstractions;
using NosCore.Instances.Scripting;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ChannelCommunicationService.Handlers;
using NosCore.GameObject.Services.ExchangeService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.PathfindingService;
using NosCore.Networking;
using NosCore.Networking.Encoding;
using NosCore.Networking.Encoding.Filter;
using NosCore.Networking.SessionGroup;
using NosCore.Networking.SessionRef;
using NosCore.PacketHandlers.Generated;
using NosCore.PacketHandlers.Login;
using NosCore.Packets;
using NosCore.Packets.Interfaces;
using NosCore.PathFinder.Heuristic;
using NosCore.PathFinder.Interfaces;
using NosCore.Shared.Helpers;
using NosCore.Shared.Authentication;
using NosCore.Shared.Configuration;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Serilog;
using Wolverine;
using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace NosCore.WorldServer
{
    public static class WorldServerBootstrap
    {
        private const string Title = "NosCore - WorldServer";
        private const string ConsoleText = "WORLD SERVER - NosCoreIO";

        private static void InitializeConfiguration(string[] args, IServiceCollection services)
        {
            var conf = ConfiguratorBuilder.InitializeConfiguration(args, new[] { "logger.yml", "world.yml" });
            var worldConfiguration = conf.Get<WorldConfiguration>()
                ?? throw new InvalidOperationException("The WorldConfiguration section could not be read.");
            DatabaseReadiness.EnsureUpToDate(worldConfiguration.Database.ConnectionString);
            services.AddNosCoreContext(worldConfiguration.Database.ConnectionString);
            services.AddOptions<WorldConfiguration>().Bind(conf).ValidateDataAnnotations();
            services.AddOptions<ServerConfiguration>().Bind(conf).ValidateDataAnnotations();
            services.AddOptions<WebApiConfiguration>().Bind(conf.GetSection(nameof(LoginConfiguration.MasterCommunication))).ValidateDataAnnotations();

            Logger.PrintHeader(ConsoleText);
            CultureInfo.DefaultThreadCurrentCulture = new(worldConfiguration.Language.ToString());
        }

        private static void InitializeContainer(ContainerBuilder containerBuilder)
        {
            containerBuilder.RegisterModule(new PersistenceModule((b, t) =>
            {
                foreach (var tgo in typeof(MapWorld).Assembly.GetTypes().Where(t.IsAssignableFrom))
                {
                    b.RegisterType(tgo);
                    if (!GameObjectMapper.BuildsThroughContainer(tgo))
                    {
                        continue;
                    }

                    b.RegisterType(typeof(GameObjectMapper<,>).MakeGenericType(t, tgo))
                        .As(typeof(IGameObjectMapper<>).MakeGenericType(t))
                        .AutoActivate();
                }
            }));
            containerBuilder.RegisterType<MapsterMapper.Mapper>().AsImplementedInterfaces();
            containerBuilder.RegisterPacketSerializers(PacketTypes.World());

            //NosCore.Configuration
            containerBuilder.RegisterAssemblyTypes(typeof(ChannelHubClient).Assembly)
                .Where(t => t.Name.EndsWith("HubClient") && t.Name != nameof(ChannelHubClient))
                .AsImplementedInterfaces()
                .SingleInstance();
            containerBuilder.RegisterType<ChannelHubClient>().AsImplementedInterfaces().SingleInstance();

            containerBuilder.Register(c =>
            {
                var configuration = c.Resolve<IOptions<WorldConfiguration>>();
                return new Channel
                {
                    MasterCommunication = configuration.Value.MasterCommunication,
                    ClientName = configuration.Value.ServerName ?? throw new InvalidOperationException("ServerName is not configured."),
                    ClientType = ServerType.WorldServer,
                    ConnectedAccountLimit = configuration.Value.ConnectedAccountLimit,
                    Port = configuration.Value.Port,
                    DisplayPort = configuration.Value.DisplayPort,
                    DisplayHost = configuration.Value.DisplayHost,
                    ServerId = configuration.Value.ServerId,
                    StartInMaintenance = configuration.Value.StartInMaintenance,
                    IsAct4 = configuration.Value.Act4Channel,
                    Host = configuration.Value.Host ?? throw new InvalidOperationException("Host is not configured."),
                };
            });
            containerBuilder.RegisterHasher();

            //NosCore.Controllers
            containerBuilder.RegisterTypes(GeneratedPacketHandlers.WorldHandlerTypes)
                .AsImplementedInterfaces();

            //NosCore.Core
            containerBuilder.RegisterModule<NetworkingModule>();
            containerBuilder.RegisterType<WorldDecoder>().AsImplementedInterfaces();
            containerBuilder.RegisterType<WorldEncoder>().AsImplementedInterfaces();
            containerBuilder.Register(x => new List<IRequestFilter>()).As<IEnumerable<IRequestFilter>>();
            containerBuilder.RegisterType<WorldPacketHandlingStrategy>().As<IPacketHandlingStrategy>().SingleInstance();
            containerBuilder.RegisterAssemblyTypes(typeof(ISessionDisconnectHandler).Assembly)
                .Where(t => typeof(ISessionDisconnectHandler).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract)
                .AsImplementedInterfaces();
            containerBuilder.Register(c =>
            {
                var conf = c.Resolve<IOptions<WorldConfiguration>>();
                return new PipelineConfiguration { UseDelimiter = true, Language = conf.Value.Language };
            }).As<IPipelineConfiguration>().SingleInstance();


            // IIdService / pathfinder heuristic / session + map registries / hub clients /
            // combat pipeline are all registered in IServiceCollection by
            // WolverineDependencyRegistrar.RegisterDependencies so Wolverine can see them
            // at codegen time. AutofacServiceProviderFactory.Populate() copies those
            // registrations into the Autofac container at host-build, which is why they
            // aren't duplicated here — registering them on both sides would produce the
            // "An item with the same key..." runtime errors (see PersistenceModule.MirrorTo
            // comment for the same pattern on the DAO side).

            containerBuilder.Register(_ => new CsxInstanceScriptLoader(Path.Combine(AppContext.BaseDirectory, "instances")))
                .As<IInstanceScriptLoader>()
                .SingleInstance();

            containerBuilder.RegisterAssemblyTypes(typeof(MapWorld).Assembly)
                .Where(t => typeof(IDto).IsAssignableFrom(t))
                .AsSelf();

            containerBuilder
                .RegisterAssemblyTypes(typeof(ChannelCommunicationMessageHandler<>).Assembly)
                .Where(t => typeof(IChannelCommunicationMessageHandler<NosCore.GameObject.InterChannelCommunication.Messages.IMessage>).IsAssignableFrom(t))
                .SingleInstance()
                .AsImplementedInterfaces();
        }


        public static async Task Main(string[] args)
        {
            await ProcessBoundary.RunAsync<DatabaseNotReadyException>(() => BuildHost(args).RunAsync(), true);
        }

        private static IHost BuildHost(string[] args)
        {
            var configuration = ConfiguratorBuilder.InitializeConfiguration(args, new[] { "world.yml" });
            var server = configuration.Get<ServerConfiguration>() ?? new ServerConfiguration();
            return Host.CreateDefaultBuilder(args)
                .UseSerilog()
                .UseNosCoreWolverine(configuration, InterChannelNode.For("NosCore.WorldServer", "world", server.Host, server.Port),
                    opts => opts.Discovery.IncludeAssembly(typeof(NoS0575PacketHandler).Assembly))
                .UseServiceProviderFactory(new AutofacServiceProviderFactory())
                .ConfigureContainer<ContainerBuilder>(InitializeContainer)
                .ConfigureServices((hostContext, services) =>
                {
                    ConsoleHelper.SetTitle(Title);

                    InitializeConfiguration(args, services);

                    services.AddLogging(builder => builder.AddFilter("Microsoft", LogLevel.Warning));
                    services.AddNosCoreTelemetry("NosCore.WorldServer");

                    services.AddI18NLogs();
                    services.AddTransient(typeof(IGameLanguageLocalizer), typeof(GameLanguageLocalizer));
                    services.AddTransient(typeof(ILogLanguageLocalizer<LanguageKey>),
                        typeof(LogLanguageLocalizer<LanguageKey, LocalizedResources>));

                    if (configuration.GetValue<bool>(nameof(WorldConfiguration.TestClock)))
                    {
                        var adjustable = new AdjustableTimeProvider();
                        services.AddSingleton(adjustable);
                        services.AddSingleton<TimeProvider>(adjustable);
                        services.AddHostedService<ClockCommandReader>();
                    }
                    else
                    {
                        services.AddSingleton(TimeProvider.System);
                    }

                    services.AddSingleton<IClock>(s => new TimeProviderClock(s.GetRequiredService<TimeProvider>()));

                    // ID services, session/map registries, hub clients, pathfinder and the
                    // combat pipeline live behind a single registrar. Registering them once
                    // in IServiceCollection — Autofac populates from it — keeps Wolverine
                    // codegen and Autofac runtime resolution on the same view of the world.

                    // Scan the Algorithm package for *Service classes. GameObject-side
                    // *Service/*Queue/*Ai/etc. are handled by the registrar below
                    // with lifetime driven off the ISingletonService marker.
                    foreach (var implType in typeof(IExperienceService).Assembly.GetTypes()
                                 .Where(t => t.Name.EndsWith("Service") && t.IsClass && !t.IsAbstract))
                    {
                        foreach (var iface in implType.GetInterfaces())
                        {
                            services.AddTransient(iface, implType);
                        }
                        services.AddTransient(implType);
                    }

                    NosCore.Database.Hosting.PersistenceModule.MirrorTo(services);
                    NosCore.GameObject.Messaging.WolverineDependencyRegistrar.RegisterDependencies(services);

                    services.RemoveAll<IHttpMessageHandlerBuilderFilter>();
                    services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(60));
                    services.AddHostedService<WorldServer>();
                    services.AddHostedService<NosCore.GameObject.Services.EventService.EventSchedule>();
                    services.AddHostedService(sp => new RecurringMessagePublisher<SaveAllSessionsMessage>(
                        sp.GetRequiredService<IMessageBus>(),
                        sp.GetRequiredService<ILogger<RecurringMessagePublisher<SaveAllSessionsMessage>>>(),
                        sp.GetRequiredService<ILogLanguageLocalizer<LogLanguageKey>>(),
                        sp.GetRequiredService<TimeProvider>(),
                        TimeSpan.FromMinutes(5)));
                    services.AddHostedService(sp => new RecurringMessagePublisher<RemindTimedItemsMessage>(
                        sp.GetRequiredService<IMessageBus>(),
                        sp.GetRequiredService<ILogger<RecurringMessagePublisher<RemindTimedItemsMessage>>>(),
                        sp.GetRequiredService<ILogLanguageLocalizer<LogLanguageKey>>(),
                        sp.GetRequiredService<TimeProvider>(),
                        TimeSpan.FromMinutes(10)));
                    services.AddHostedService(sp => new RecurringMessagePublisher<RemoveTimeoutStaticBonusesMessage>(
                        sp.GetRequiredService<IMessageBus>(),
                        sp.GetRequiredService<ILogger<RecurringMessagePublisher<RemoveTimeoutStaticBonusesMessage>>>(),
                        sp.GetRequiredService<ILogLanguageLocalizer<LogLanguageKey>>(),
                        sp.GetRequiredService<TimeProvider>(),
                        TimeSpan.FromMinutes(5)));
                    services.AddHostedService(sp => new RecurringMessagePublisher<RemoveExpiredItemsMessage>(
                        sp.GetRequiredService<IMessageBus>(),
                        sp.GetRequiredService<ILogger<RecurringMessagePublisher<RemoveExpiredItemsMessage>>>(),
                        sp.GetRequiredService<ILogLanguageLocalizer<LogLanguageKey>>(),
                        sp.GetRequiredService<TimeProvider>(),
                        TimeSpan.FromMinutes(1)));
                    services.AddHostedService(sp => new RecurringMessagePublisher<RefreshMinilandPointsMessage>(
                        sp.GetRequiredService<IMessageBus>(),
                        sp.GetRequiredService<ILogger<RecurringMessagePublisher<RefreshMinilandPointsMessage>>>(),
                        sp.GetRequiredService<ILogLanguageLocalizer<LogLanguageKey>>(),
                        sp.GetRequiredService<TimeProvider>(),
                        TimeSpan.FromMinutes(1)));
                    services.AddHostedService(sp => new RecurringMessagePublisher<ResetMasterArenaMessage>(
                        sp.GetRequiredService<IMessageBus>(),
                        sp.GetRequiredService<ILogger<RecurringMessagePublisher<ResetMasterArenaMessage>>>(),
                        sp.GetRequiredService<ILogLanguageLocalizer<LogLanguageKey>>(),
                        sp.GetRequiredService<TimeProvider>(),
                        TimeSpan.FromMinutes(1)));
                    services.AddHostedService(sp => new RecurringMessagePublisher<RefillSpecialistPointsMessage>(
                        sp.GetRequiredService<IMessageBus>(),
                        sp.GetRequiredService<ILogger<RecurringMessagePublisher<RefillSpecialistPointsMessage>>>(),
                        sp.GetRequiredService<ILogLanguageLocalizer<LogLanguageKey>>(),
                        sp.GetRequiredService<TimeProvider>(),
                        TimeSpan.FromMinutes(1)));
                    services.AddHostedService(sp => new RecurringMessagePublisher<ResetGlacernonSeasonMessage>(
                        sp.GetRequiredService<IMessageBus>(),
                        sp.GetRequiredService<ILogger<RecurringMessagePublisher<ResetGlacernonSeasonMessage>>>(),
                        sp.GetRequiredService<ILogLanguageLocalizer<LogLanguageKey>>(),
                        sp.GetRequiredService<TimeProvider>(),
                        TimeSpan.FromMinutes(1)));
                    services.AddHostedService(sp => new RecurringMessagePublisher<RefreshGroupBarsMessage>(
                        sp.GetRequiredService<IMessageBus>(),
                        sp.GetRequiredService<ILogger<RecurringMessagePublisher<RefreshGroupBarsMessage>>>(),
                        sp.GetRequiredService<ILogLanguageLocalizer<LogLanguageKey>>(),
                        sp.GetRequiredService<TimeProvider>(),
                        TimeSpan.FromSeconds(2)));
                    services.AddHostedService(sp => new RecurringMessagePublisher<DrainSpecialistPointsMessage>(
                        sp.GetRequiredService<IMessageBus>(),
                        sp.GetRequiredService<ILogger<RecurringMessagePublisher<DrainSpecialistPointsMessage>>>(),
                        sp.GetRequiredService<ILogLanguageLocalizer<LogLanguageKey>>(),
                        sp.GetRequiredService<TimeProvider>(),
                        TimeSpan.FromSeconds(1)));
                    services.AddHostedService(sp => new RecurringMessagePublisher<TickFactionWarMessage>(
                        sp.GetRequiredService<IMessageBus>(),
                        sp.GetRequiredService<ILogger<RecurringMessagePublisher<TickFactionWarMessage>>>(),
                        sp.GetRequiredService<ILogLanguageLocalizer<LogLanguageKey>>(),
                        sp.GetRequiredService<TimeProvider>(),
                        TimeSpan.FromSeconds(1)));
                    services.AddHostedService(sp => new RecurringMessagePublisher<TickMaintenanceMessage>(
                        sp.GetRequiredService<IMessageBus>(),
                        sp.GetRequiredService<ILogger<RecurringMessagePublisher<TickMaintenanceMessage>>>(),
                        sp.GetRequiredService<ILogLanguageLocalizer<LogLanguageKey>>(),
                        sp.GetRequiredService<TimeProvider>(),
                        TimeSpan.FromSeconds(1)));
                    services.AddHostedService(sp => new RecurringMessagePublisher<RetryHeldParcelsMessage>(
                        sp.GetRequiredService<IMessageBus>(),
                        sp.GetRequiredService<ILogger<RecurringMessagePublisher<RetryHeldParcelsMessage>>>(),
                        sp.GetRequiredService<ILogLanguageLocalizer<LogLanguageKey>>(),
                        sp.GetRequiredService<TimeProvider>(),
                        TimeSpan.FromMinutes(1)));
                    services.AddHostedService(sp => new RecurringMessagePublisher<TickTimeSpacesMessage>(
                        sp.GetRequiredService<IMessageBus>(),
                        sp.GetRequiredService<ILogger<RecurringMessagePublisher<TickTimeSpacesMessage>>>(),
                        sp.GetRequiredService<ILogLanguageLocalizer<LogLanguageKey>>(),
                        sp.GetRequiredService<TimeProvider>(),
                        TimeSpan.FromSeconds(1)));

                    TypeAdapterConfig.GlobalSettings.AllowImplicitSourceInheritance = false;
                    TypeAdapterConfig.GlobalSettings.ForDestinationType<IPacket>().Ignore(s => s.ValidationResult);
                    TypeAdapterConfig.GlobalSettings.ForDestinationType<I18NString>().BeforeMapping(s => s.Clear());
                    TypeAdapterConfig.GlobalSettings.Default.IgnoreMember((member, side)
                        => ((side == MemberSide.Destination) && member.Type.GetInterfaces().Contains(typeof(IEntity))) || (member.Type.GetGenericArguments().Any() && member.Type.GetGenericArguments()[0].GetInterfaces().Contains(typeof(IEntity))));
                    TypeAdapterConfig.GlobalSettings.When(s => !s.SourceType.IsAssignableFrom(s.DestinationType))
                        .IgnoreMember((member, side) => typeof(I18NString).IsAssignableFrom(member.Type));
                    TypeAdapterConfig.GlobalSettings.EnableJsonMapping();
                    TypeAdapterConfig.GlobalSettings.Compiler = exp => exp.CompileFast();
                })
                .Build();
        }
    }
}
