//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Core.I18N;
using Autofac;
using Autofac.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NosCore.Core;
using NosCore.Core.Encryption;
using NosCore.Core.Hosting;
using NosCore.GameObject.Messaging;
using NosCore.Core.Observability;
using NosCore.Core.Services.IdService;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.Database;
using NosCore.Database.Hosting;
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
using NosCore.Algorithm.ShellService;
using NosCore.GameObject.InterChannelCommunication.Hubs.FamilyHub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.AbsenceService;
using NosCore.GameObject.Services.AuthService;
using NosCore.GameObject.Services.BazaarService;
using NosCore.GameObject.Services.CharacterRankingService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.FriendService;
using NosCore.GameObject.Services.MailService;
using NosCore.Shared.Helpers;
using NosCore.Shared.Authentication;
using NosCore.Shared.Configuration;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ShellOptionService;
using Serilog;
using System;
using System.Globalization;
using NosCore.GameObject.Generated;
using System.Linq;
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
            await ProcessBoundary.RunAsync<DatabaseNotReadyException>(async () =>
            {
                var app = BuildApp(args);
                await app.Services.GetRequiredService<IBazaarRegistry>().LoadAsync();
                await app.Services.GetRequiredService<IParcelRegistry>().LoadAsync();
                await app.RunOrGenerateHandlersAsync(args);
            }, false);
        }

        private static WebApplication BuildApp(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);
            builder.Configuration.AddConfiguration(
                ConfiguratorBuilder.InitializeConfiguration(args, new[] { "logger.yml", "master.yml" }));

            ConsoleHelper.SetTitle(Title);
            Logger.PrintHeader(ConsoleText);

            builder.Host.UseNosCoreLogging("NosCore.MasterServer");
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
            services.AddTranslations();

            var masterConfiguration = configuration.Get<MasterConfiguration>()
                ?? throw new InvalidOperationException("The MasterConfiguration section could not be read.");

            services.Configure<KestrelServerOptions>(options => options.ListenAnyIP(masterConfiguration.WebApi.Port));
            var model = DatabaseReadiness.EnsureUpToDate(masterConfiguration.Database.ConnectionString);
            services.AddNosCoreContext(masterConfiguration.Database.ConnectionString, model);
            services.AddSystemClock();
            services.AddMasterHubs();
            services.AddTransient(static provider => ActivatorUtilities.CreateInstance<PubSubHub>(provider));
            services.AddSingleton(static provider => ActivatorUtilities.CreateInstance<ChannelHub>(provider));
            services.AddSingleton<IChannelHub>(static provider => provider.GetRequiredService<ChannelHub>());

            services.RemoveAll<IHttpMessageHandlerBuilderFilter>();
            services.AddLogging(b => b.AddFilter("Microsoft", LogLevel.Warning));
            services.AddNosCoreTelemetry("NosCore.MasterServer", includeAspNetCore: true);

            builder.Host.UseNosCoreWolverine(configuration, InterChannelNode.Master(),
                [.. MasterHubs.Receivers, typeof(ChannelHub), typeof(PubSubHub)]);

            services.AddHealthChecks().AddDbContextCheck<NosCoreContext>("database");

            services.AddHostedService<MasterServer>();
            services.AddHostedService<ChannelPresenceMonitor>();
            services.AddHostedService<AbsenceMonitor>();
            services.AddHostedService<CatchUpMonitor>();
            services.AddHostedService<BazaarExpiryMonitor>();
            services.AddHostedService<MissedMailMonitor>();
            services.AddHostedService<CharacterRankingMonitor>();
            services.AddHostedService<FamilyRankingMonitor>();
        }

        private static void InitializeContainer(ContainerBuilder containerBuilder)
        {
            containerBuilder.Register(c => new MasterClientList { StartedAt = c.Resolve<IClock>().GetCurrentInstant() }).SingleInstance();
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
            containerBuilder.RegisterModule(new PersistenceModule
            {
                LoadsStaticList = static type => type == typeof(ItemDto) || type == typeof(TrainedSpecialistDto) || type == typeof(FamilyQuestDto),
            });
            containerBuilder.Register<IIdService<ChannelInfo>>(_ => new IdService<ChannelInfo>(1)).SingleInstance();

            containerBuilder.RegisterType<BazaarRegistry>().As<IBazaarRegistry>().SingleInstance();
            containerBuilder.RegisterType<FriendRequestRegistry>().As<IFriendRequestRegistry>().SingleInstance();
            containerBuilder.RegisterType<ParcelRegistry>().As<IParcelRegistry>().SingleInstance();
            containerBuilder.RegisterType<ItemCatalog>().As<IItemCatalog>().SingleInstance();

            containerBuilder.RegisterTypes(GeneratedTypeScans.Hubs.Where(t => t != typeof(ChannelHub)).ToArray())
                .AsSelf()
                .AsImplementedInterfaces();
            containerBuilder.RegisterTypes(GeneratedTypeScans.Services.Where(t => t != typeof(AuthCodeService)).ToArray())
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
            containerBuilder.RegisterType<ChampionShellService>().As<IChampionShellService>().SingleInstance();
            containerBuilder.RegisterType<ChampionOptionService>().As<IChampionOptionService>().SingleInstance();
            containerBuilder.RegisterType<BazaarFeeService>().As<IBazaarFeeService>().SingleInstance();
            containerBuilder.RegisterType<RandomProvider>().As<IRandomProvider>().SingleInstance();
        }

        private static void ConfigurePipeline(WebApplication app)
        {
            app.UseRouting();
            CultureInfo.DefaultThreadCurrentCulture = new(app.Services.GetRequiredService<IOptions<MasterConfiguration>>().Value.Language.ToString());

            app.MapHealthEndpoints();
        }
    }
}
