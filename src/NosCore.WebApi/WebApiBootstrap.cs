//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Database.Mapping;
using Autofac;
using Autofac.Extensions.DependencyInjection;
using Serilog;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.Core.Encryption;
using NosCore.Core.Observability;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Database;
using NosCore.Database.Entities;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.Messaging;
using NosCore.Shared.Authentication;
using NosCore.Shared.Configuration;
using NosCore.Shared.I18N;
using System;

namespace NosCore.WebApi
{
    public class WebApiBootstrap
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);
            builder.Services.AddControllers();
            builder.Services.AddRazorPages();
            builder.Services.AddHealthChecks()
                .AddDbContextCheck<NosCoreContext>("database");
            builder.Services.AddNosCoreTelemetry("NosCore.WebApi", includeAspNetCore: true);
            var conf = ConfiguratorBuilder.InitializeConfiguration(args, new[] { "logger.yml", "api.yml" });
            var loginConfiguration = conf.Get<ApiConfiguration>()
                ?? throw new InvalidOperationException("The ApiConfiguration section could not be read.");
            try
            {
                DatabaseReadiness.EnsureUpToDate(loginConfiguration.Database.ConnectionString);
            }
            catch (DatabaseNotReadyException notReady)
            {
                Console.WriteLine(notReady.Message);
                Environment.ExitCode = 1;
                return;
            }

            builder.Services.AddNosCoreContext(loginConfiguration.Database.ConnectionString);
            builder.Services.AddOptions<LoginConfiguration>().Bind(conf).ValidateDataAnnotations();
            builder.Services.AddOptions<ServerConfiguration>().Bind(conf).ValidateDataAnnotations();
            builder.Services.AddOptions<WebApiConfiguration>().Bind(conf.GetSection(nameof(ApiConfiguration.MasterCommunication))).ValidateDataAnnotations();
            builder.Services.AddI18NLogs();

            builder.Services.ConfigureOptions<NosCore.Core.ConfigureJwtBearerOptions>();
            builder.Services.AddAuthentication(c => c.DefaultScheme = JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
            builder.Services.AddAuthorization();

            builder.Host.UseNosCoreWolverine(conf,
                InterChannelNode.For("NosCore.WebApi", "webapi", loginConfiguration.Host, loginConfiguration.Port),
                opts => opts.Discovery.DisableConventionalDiscovery());
            builder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory());
            builder.Host.ConfigureContainer<ContainerBuilder>(
                containerBuilder =>
                {
                    // Talk to the shared auth-code store on MasterServer via the
                    // AuthHub client rather than using a local AuthCodeService —
                    // otherwise codes stored here never reach the LoginServer
                    // process that has to validate them.
                    containerBuilder.RegisterType<AuthHubClient>().AsImplementedInterfaces();
                    containerBuilder.RegisterType<NosCoreContext>().As<DbContext>();
                    containerBuilder.RegisterType<Dao<Account, AccountDto, long>>().As<IDao<AccountDto, long>>().SingleInstance();
                    containerBuilder.RegisterInstance(EntityMapper.Instance).AsImplementedInterfaces();

                    containerBuilder.RegisterHasher();
                });

            var app = builder.Build();
            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Error");
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseStaticFiles();

            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapRazorPages();
            app.MapControllers();
            app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
            app.MapHealthChecks("/health/ready").AllowAnonymous();
            app.Run();
        }
    }
}
