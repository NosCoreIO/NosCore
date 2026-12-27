//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using NosCore.Core.Time;
using NosCore.Shared.Configuration;

namespace NosCore.Core.Hosting
{
    public static class HostDefaults
    {
        public static void ApplyHostLanguage(this LanguageConfiguration configuration)
        {
            var culture = new CultureInfo(configuration.Language.ToString());
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
        }

        public static IServiceCollection AddSystemClock(this IServiceCollection services) =>
            services.AddClock(TimeProvider.System);

        public static IServiceCollection AddClock(this IServiceCollection services, TimeProvider time)
        {
            services.AddSingleton(time);
            services.AddSingleton<IClock>(new TimeProviderClock(time));
            return services;
        }

        // Live answers as long as the process runs; ready also checks the database.
        public static void MapHealthEndpoints(this IEndpointRouteBuilder endpoints)
        {
            endpoints.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous().DisableRateLimiting();
            endpoints.MapHealthChecks("/health/ready").AllowAnonymous().DisableRateLimiting();
        }
    }
}
