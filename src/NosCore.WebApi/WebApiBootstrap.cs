//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.AspNetCore.Hosting;
using NosCore.Core.I18N;
using Autofac;
using Autofac.Extensions.DependencyInjection;
using Serilog;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.Core;
using NosCore.Data.Enumerations.I18N;
using NosCore.WebApi.Authentication;
using NosCore.Core.Encryption;
using NosCore.Core.Hosting;
using NosCore.Core.Observability;
using NosCore.Database;
using NosCore.Database.Hosting;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.AuthService;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.Shared.Authentication;
using NosCore.Shared.Configuration;
using NosCore.Shared.I18N;
using System;
using System.Linq;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace NosCore.WebApi
{
    public class WebApiBootstrap
    {
        // Every request here is a short form, and anyone may send one.
        private const long LargestRequest = 64 * 1024;

        public static async Task Main(string[] args)
        {
            await ProcessBoundary.RunAsync<StartupRefusedException>(() => BuildApp(args).RunOrGenerateHandlersAsync(args, "API_PORT"), false);
        }

        private static WebApplication BuildApp(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);
            builder.Services.AddControllers()
                .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
            builder.Services.AddProblemDetails();
            builder.Services.AddHealthChecks()
                .AddDbContextCheck<NosCoreContext>("database");
            builder.Services.AddNosCoreTelemetry("NosCore.WebApi", includeAspNetCore: true);
            builder.Services.AddSystemClock();
            var conf = ConfiguratorBuilder.InitializeConfiguration(args, new[] { "logger.yml", "api.yml" });
            builder.Host.UseNosCoreLogging("NosCore.WebApi", handlesMessages: false);
            var loginConfiguration = conf.Get<ApiConfiguration>()
                ?? throw new InvalidOperationException("The ApiConfiguration section could not be read.");
            loginConfiguration.ApplyHostLanguage();
            var model = DatabaseReadiness.EnsureUpToDate(loginConfiguration.Database.ConnectionString);

            builder.WebHost.ConfigureKestrel(options =>
            {
                options.ListenAnyIP(loginConfiguration.Port);
                options.Limits.MaxRequestBodySize = LargestRequest;
            });
            builder.Services.AddNosCoreContext(loginConfiguration.Database.ConnectionString, model);
            builder.Services.AddOptions<LoginConfiguration>().Bind(conf).ValidateDataAnnotations();
            builder.Services.AddOptions<ServerConfiguration>().Bind(conf).ValidateDataAnnotations();
            builder.Services.AddOptions<HashingConfiguration>().Bind(conf);
            builder.Services.AddRequestLimit(conf);
            builder.Services.AddI18NLogs();
            builder.Services.AddTranslations();

            builder.Services.AddSingleton<JwtSigning>();
            builder.Services.ConfigureOptions<Authentication.ConfigureJwtBearerOptions>();
            builder.Services.AddAuthentication(c => c.DefaultScheme = JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
            // Sign-in is by token alone, so nothing here uses the cookie keys this service looks for at startup.
            builder.Services.Remove(builder.Services.Single(s => s.ServiceType == typeof(IHostedService)
                && s.ImplementationType?.Assembly == typeof(KeyManagementOptions).Assembly));
            builder.Services.AddAuthorization();

            builder.Host.UseNosCoreWolverine(conf,
                InterChannelNode.For("NosCore.WebApi", "webapi", loginConfiguration.Host, loginConfiguration.Port), []);
            builder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory());
            builder.Host.ConfigureContainer<ContainerBuilder>(
                containerBuilder =>
                {
                    // Talk to the shared auth-code store on MasterServer via the
                    // AuthHub client rather than using a local AuthCodeService —
                    // otherwise codes stored here never reach the LoginServer
                    // process that has to validate them.
                    containerBuilder.RegisterType<AuthHubClient>().AsImplementedInterfaces();
                    containerBuilder.RegisterType<PasswordSignInService>().AsImplementedInterfaces();
                    containerBuilder.RegisterType<PlayerActionLogSearch>().AsImplementedInterfaces();
                    containerBuilder.RegisterModule(new PersistenceModule { LoadsStaticList = static _ => false });

                    containerBuilder.RegisterHasher();
                });

            var app = builder.Build();
            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler();
            }

            app.UseRouting();
            app.UseRateLimiter();

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapControllers();
            app.MapHealthEndpoints();

            var logger = app.Services.GetRequiredService<ILogger<WebApiBootstrap>>();
            var logLanguage = app.Services.GetRequiredService<ILogLanguageLocalizer<LogLanguageKey>>();
            app.Lifetime.ApplicationStarted.Register(() =>
            {
                StartupMemory.Release();
                logger.LogInformation(logLanguage[LogLanguageKey.SUCCESSFULLY_LOADED]);
            });
            return app;
        }
    }
}
