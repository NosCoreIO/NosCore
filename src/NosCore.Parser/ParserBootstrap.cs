//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Autofac;
using Autofac.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NosCore.Core.I18N;
using NosCore.Algorithm.MateHpService;
using NosCore.Algorithm.MateMpService;
using NosCore.Algorithm.MonsterStatService;
using NosCore.Core;
using NosCore.Core.Hosting;
using NosCore.Database;
using NosCore.Database.Hosting;
using NosCore.Parser.Parsers;
using NosCore.Shared.Helpers;
using NosCore.Shared.Configuration;
using NosCore.Shared.I18N;
using Serilog;
using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;

namespace NosCore.Parser
{
    public static class ParserBootstrap
    {
        private const string Title = "NosCore - Parser";
        private const string ConsoleText = "PARSER - NosCoreIO";

        private static void InitializeConfiguration(string[] args, IServiceCollection services)
        {
            var conf = ConfiguratorBuilder.InitializeConfiguration(args, new[] { "logger.yml", "parser.yml" });
            var parserConfiguration = conf.Get<ParserConfiguration>()
                ?? throw new InvalidOperationException("The ParserConfiguration section could not be read.");
            services.AddNosCoreContext(parserConfiguration.Database.ConnectionString);
            services.AddOptions<ParserConfiguration>().Bind(conf).ValidateDataAnnotations();
            Logger.GetLoggerConfiguration().CreateLogger();
            Logger.PrintHeader(ConsoleText);
            CultureInfo.DefaultThreadCurrentCulture = new(parserConfiguration.Language.ToString());
        }

        private static void InitializeContainer(ContainerBuilder containerBuilder)
        {
            containerBuilder.RegisterModule(new PersistenceModule
            {
                LoadsStaticList = static _ => false,
                MigratesOnStart = true,
            });
            containerBuilder.RegisterAssemblyTypes(typeof(CardParser).Assembly)
                .Where(t => t.Name.EndsWith("Parser") && !t.IsGenericType)
                .AsSelf();
            containerBuilder.RegisterGeneric(typeof(I18NParser<,>));

            containerBuilder.RegisterType<MateHpService>().As<IMateHpService>().SingleInstance();
            containerBuilder.RegisterType<MateMpService>().As<IMateMpService>().SingleInstance();
            containerBuilder.RegisterType<MonsterStatService>().As<IMonsterStatService>().SingleInstance();
            containerBuilder.RegisterType<ImportFactory>();
            containerBuilder.RegisterType<PacketTrace>();
        }

        public static async Task Main(string[] args)
        {
            var cli = ParserCliOptions.Parse(args);
            await ProcessBoundary.RunAsync<StartupRefusedException>(() => cli.HasFolder && !Directory.Exists(cli.Folder)
                ? throw new StartupRefusedException($"The folder {cli.Folder} does not exist. Give --folder the parser input folder.")
                : BuildHost(args, cli).RunAsync(), !cli.HasFolder);
        }

        private static IHost BuildHost(string[] args, ParserCliOptions cli)
        {
            return new HostBuilder()
                .UseSerilog()
                .UseConsoleLifetime()
                .UseServiceProviderFactory(new AutofacServiceProviderFactory())
                .ConfigureContainer<ContainerBuilder>(InitializeContainer)
                .ConfigureServices((hostContext, services) =>
                {
                    ConsoleHelper.SetTitle(Title);

                    InitializeConfiguration(args, services);

                    services.AddSingleton(cli);
                    services.AddI18NLogs();
                    services.AddTranslations();
                    services.AddLogging(builder => builder.AddFilter("Microsoft", LogLevel.Warning));
                    services.Configure<ConsoleLifetimeOptions>(o => o.SuppressStatusMessages = true);
                    services.AddHostedService<Parser>();
                })
                .Build();
        }
    }
}
