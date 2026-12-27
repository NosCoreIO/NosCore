//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Autofac;
using Autofac.Extensions.DependencyInjection;
#if DEBUG
using Microsoft.EntityFrameworkCore.Diagnostics;
#endif
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NosCore.Core;
using NosCore.Core.Configuration;
using NosCore.Core.Time;
using NosCore.Core.Encryption;
using NosCore.Core.Hosting;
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
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.GameObject.Messaging.ScheduledJobs;
using NosCore.GameObject.Services.ChannelCommunicationService;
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
using NosCore.GameObject.Services.PacketHandlerService;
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
using NosCore.GameObject.Generated;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace NosCore.WorldServer
{
    public static class WorldServerBootstrap
    {
        private const string Title = "NosCore - WorldServer";
        private const string ConsoleText = "WORLD SERVER - NosCoreIO";

        private static void InitializeConfiguration(IConfiguration conf, IServiceCollection services)
        {
            var worldConfiguration = conf.Get<WorldConfiguration>()
                ?? throw new InvalidOperationException("The WorldConfiguration section could not be read.");
            var model = DatabaseReadiness.EnsureUpToDate(worldConfiguration.Database.ConnectionString);
            services.AddNosCoreContext(worldConfiguration.Database.ConnectionString, model);
#if DEBUG
            services.AddSingleton<IInterceptor, HeldMapGuard>();
#endif
            services.AddOptions<WorldConfiguration>().Bind(conf).ValidateDataAnnotations();
            services.AddOptions<ServerConfiguration>().Bind(conf).ValidateDataAnnotations();
            services.AddOptions<PacketLimitConfiguration>().Bind(conf.GetSection("PacketLimit")).ValidateDataAnnotations();
            services.AddOptions<WebApiConfiguration>().Bind(conf.GetSection(nameof(LoginConfiguration.MasterCommunication))).ValidateDataAnnotations();

            Logger.PrintHeader(ConsoleText);
            CultureInfo.DefaultThreadCurrentCulture = new(worldConfiguration.Language.ToString());
        }

        // Game events and NPC dialog choices are dispatched by NosCore itself, so Wolverine
        // only takes the channel messages and what is published on its bus.
        private static bool HandlesBusMessage(Type type) =>
            type is { IsClass: true, IsAbstract: false }
            && type.Namespace?.StartsWith(typeof(IGameEventDispatcher).Namespace ?? "", StringComparison.Ordinal) == true
            && !type.IsAssignableTo(typeof(INrunEventHandler))
            && type.GetMethods(BindingFlags.Public | BindingFlags.Instance).Any(method =>
                method.Name is "Handle" or "HandleAsync"
                && method.GetParameters() is [var message, ..]
                && !message.ParameterType.IsAssignableTo(typeof(IGameEvent)));

        private static void InitializeContainer(ContainerBuilder containerBuilder)
        {
            containerBuilder.RegisterModule(new PersistenceModule());
            containerBuilder.RegisterWorldPacketSerializers();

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
            containerBuilder.RegisterInstance(GeneratedPacketMetadata.Instance).As<IPacketMetadataCatalog>();

            //NosCore.Core
            containerBuilder.RegisterModule<NetworkingModule>();
            containerBuilder.RegisterType<WorldDecoder>().AsImplementedInterfaces();
            containerBuilder.Register(x => new List<IRequestFilter>()).As<IEnumerable<IRequestFilter>>();
            containerBuilder.RegisterType<WorldPacketHandlingStrategy>().As<IPacketHandlingStrategy>().SingleInstance();
            containerBuilder.RegisterTypes(GeneratedTypeScans.SessionDisconnectHandlers).AsImplementedInterfaces();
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

            containerBuilder.RegisterTypes(GeneratedTypeScans.Dtos).AsSelf();

            containerBuilder.RegisterTypes(GeneratedTypeScans.ChannelCommunicationMessageHandlers)
                .SingleInstance()
                .AsImplementedInterfaces();
        }


        public static async Task Main(string[] args)
        {
            await ProcessBoundary.RunAsync<DatabaseNotReadyException>(() => BuildHost(args).RunOrGenerateHandlersAsync(args), true);
        }

        private static IHost BuildHost(string[] args)
        {
            var configuration = ConfiguratorBuilder.InitializeConfiguration(args, new[] { "logger.yml", "world.yml" });
            var server = configuration.Get<ServerConfiguration>() ?? new ServerConfiguration();
            return Host.CreateDefaultBuilder(args)
                .UseNosCoreLogging("NosCore.WorldServer")
                .UseNosCoreWolverine(configuration, InterChannelNode.For("NosCore.WorldServer", "world", server.Host, server.Port) with { HearsNews = true },
                    [typeof(ChannelMessageHandler), .. typeof(IGameEventDispatcher).Assembly.GetExportedTypes().Where(HandlesBusMessage)])
                .UseServiceProviderFactory(new AutofacServiceProviderFactory())
                .ConfigureContainer<ContainerBuilder>(InitializeContainer)
                .ConfigureServices((hostContext, services) =>
                {
                    ConsoleHelper.SetTitle(Title);

                    InitializeConfiguration(configuration, services);

                    services.AddLogging(builder => builder.AddFilter("Microsoft", LogLevel.Warning));
                    services.AddNosCoreTelemetry("NosCore.WorldServer");

                    services.AddI18NLogs();
                    services.AddTranslations();
                    services.AddTransient(typeof(IGameLanguageLocalizer), typeof(GameLanguageLocalizer));
                    services.AddTransient(typeof(ILogLanguageLocalizer<LanguageKey>),
                        typeof(LogLanguageLocalizer<LanguageKey, LocalizedResources>));

                    if (configuration.GetValue<bool>(nameof(WorldConfiguration.TestClock)))
                    {
                        var adjustable = new AdjustableTimeProvider();
                        services.AddSingleton(adjustable);
                        services.AddClock(adjustable);
                        services.AddHostedService<ClockCommandReader>();
                    }
                    else
                    {
                        services.AddSystemClock();
                    }

                    // ID services, session/map registries, hub clients, pathfinder and the
                    // combat pipeline live behind a single registrar. Registering them once
                    // in IServiceCollection — Autofac populates from it — keeps Wolverine
                    // codegen and Autofac runtime resolution on the same view of the world.

                    services.AddGeneratedAlgorithmServices();

                    NosCore.Database.Hosting.PersistenceModule.MirrorTo(services);
                    NosCore.GameObject.Messaging.WolverineDependencyRegistrar.RegisterDependencies(services);

                    services.RemoveAll<IHttpMessageHandlerBuilderFilter>();
                    services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(60));
                    services.AddHostedService<WorldServer>();
                    services.AddHostedService<NosCore.GameObject.Services.EventService.EventSchedule>();
                    services.AddRecurringMessage<SaveAllSessionsMessage>(TimeSpan.FromMinutes(5));
                    services.AddRecurringMessage<FlushPlayerActionLogMessage>(TimeSpan.FromSeconds(10));
                    services.AddRecurringMessage<RemindTimedItemsMessage>(TimeSpan.FromMinutes(10));
                    services.AddRecurringMessage<RemoveTimeoutStaticBonusesMessage>(RemoveTimeoutStaticBonusesHandler.Period.ToTimeSpan());
                    services.AddRecurringMessage<RemoveExpiredItemsMessage>(TimeSpan.FromMinutes(1));
                    services.AddRecurringMessage<RefreshMinilandPointsMessage>(TimeSpan.FromMinutes(1));
                    services.AddRecurringMessage<TickLandOfLifeMessage>(TimeSpan.FromMinutes(1));
                    services.AddRecurringMessage<ResetMasterArenaMessage>(TimeSpan.FromMinutes(1));
                    services.AddRecurringMessage<RefillSpecialistPointsMessage>(TimeSpan.FromMinutes(1));
                    services.AddRecurringMessage<RestartFamilyMissionsMessage>(TimeSpan.FromMinutes(1));
                    services.AddRecurringMessage<ResetGlacernonSeasonMessage>(TimeSpan.FromMinutes(1));
                    services.AddRecurringMessage<StartRankingMonthMessage>(TimeSpan.FromMinutes(1));
                    services.AddRecurringMessage<ShowRenewedRankingsMessage>(TimeSpan.FromMinutes(1));
                    services.AddRecurringMessage<RefreshGroupBarsMessage>(TimeSpan.FromSeconds(2));
                    services.AddRecurringMessage<DrainSpecialistPointsMessage>(TimeSpan.FromSeconds(1));
                    services.AddRecurringMessage<TickFactionWarMessage>(TimeSpan.FromSeconds(1));
                    services.AddRecurringMessage<CheckGlacernonIdleMessage>(TimeSpan.FromSeconds(5));
                    services.AddRecurringMessage<TickMaintenanceMessage>(TimeSpan.FromSeconds(1));
                    services.AddRecurringMessage<RetryHeldParcelsMessage>(TimeSpan.FromMinutes(1));
                    services.AddRecurringMessage<TickTimeSpacesMessage>(TimeSpan.FromSeconds(1));
                })
                .Build();
        }
    }
}
