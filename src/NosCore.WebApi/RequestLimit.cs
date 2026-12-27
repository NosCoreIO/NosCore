//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NosCore.Core.Hosting;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using System;
using System.Globalization;
using System.Threading.RateLimiting;

namespace NosCore.WebApi
{
    public static class RequestLimit
    {
        public static IServiceCollection AddRequestLimit(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddOptions<RequestLimitConfiguration>()
                .Bind(configuration.GetSection("RequestLimit")).ValidateDataAnnotations();
            services.AddRateLimiter(_ => { });
            services.AddOptions<RateLimiterOptions>()
                .Configure<IOptions<RequestLimitConfiguration>, ILogger<RequestLimitConfiguration>, ILogLanguageLocalizer<LogLanguageKey>>(Configure);
            return services;
        }

        private static void Configure(RateLimiterOptions options, IOptions<RequestLimitConfiguration> limit,
            ILogger<RequestLimitConfiguration> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        {
            // A flood must not fill the log either.
            var logLines = PartitionedRateLimiter.Create<string, string>(address =>
                RateLimitPartition.GetFixedWindowLimiter(address, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 1,
                    Window = TimeSpan.FromMinutes(1),
                }));

            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                RateLimitPartition.GetTokenBucketLimiter(AddressOf(context), _ => new TokenBucketRateLimiterOptions
                {
                    TokenLimit = limit.Value.Burst,
                    TokensPerPeriod = limit.Value.PerSecond,
                    ReplenishmentPeriod = TimeSpan.FromSeconds(1),
                }));
            options.OnRejected = (rejected, _) =>
            {
                if (rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait))
                {
                    rejected.HttpContext.Response.Headers.RetryAfter =
                        Math.Ceiling(wait.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                var address = AddressOf(rejected.HttpContext);
                using var line = logLines.AttemptAcquire(address);
                if (line.IsAcquired)
                {
                    logger.LogWarning(logLanguage[LogLanguageKey.REQUEST_LIMIT_REACHED], address);
                }

                return default;
            };
        }

        private static string AddressOf(HttpContext context) =>
            ClientAddress.Group(context.Connection.RemoteIpAddress?.ToString());
    }
}
