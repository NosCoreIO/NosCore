//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NosCore.Shared.I18N;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Events;

namespace NosCore.Core.Observability
{
    public static class NosCoreTelemetry
    {
        // Lines wait in memory for the collector and most installations run none.
        private const int WaitingLogLines = 10_000;

        public const string ActivitySourceName = "NosCore";
        public const string MeterName = "NosCore";

        public static readonly ActivitySource ActivitySource = new(ActivitySourceName);
        public static readonly Meter Meter = new(MeterName);

        // Configured via standard OTEL env vars: OTEL_SERVICE_NAME,
        // OTEL_RESOURCE_ATTRIBUTES, OTEL_EXPORTER_OTLP_ENDPOINT,
        // OTEL_EXPORTER_OTLP_PROTOCOL.
        public static IServiceCollection AddNosCoreTelemetry(this IServiceCollection services, string defaultServiceName, bool includeAspNetCore = false)
        {
            services.AddOpenTelemetry()
                .ConfigureResource(rb => rb.AddService(defaultServiceName))
                .WithTracing(t =>
                {
                    t.AddSource(ActivitySourceName);
                    t.AddHttpClientInstrumentation();
                    t.AddEntityFrameworkCoreInstrumentation();
                    if (includeAspNetCore)
                    {
                        t.AddAspNetCoreInstrumentation();
                    }
                    t.AddOtlpExporter();
                })
                .WithMetrics(m =>
                {
                    m.AddMeter(MeterName);
                    m.AddRuntimeInstrumentation();
                    m.AddHttpClientInstrumentation();
                    if (includeAspNetCore)
                    {
                        m.AddAspNetCoreInstrumentation();
                    }
                    m.AddOtlpExporter();
                });

            return services;
        }

        // logger.yml still decides the console and file output; the log lines also go out over OTLP
        // under the same service name as the traces, so a backend can show them with their trace.
        // A server that only sends messages would otherwise be warned at every start that it handles none.
        public static IHostBuilder UseNosCoreLogging(this IHostBuilder host, string defaultServiceName, bool handlesMessages = true)
        {
            var configuration = Logger.GetLoggerConfiguration();
            if (!handlesMessages)
            {
                configuration.MinimumLevel.Override("Wolverine.Configuration.HandlerDiscovery", LogEventLevel.Error);
            }

            Log.Logger = configuration
                .WriteTo.OpenTelemetry(o =>
                {
                    o.ResourceAttributes["service.name"] = defaultServiceName;
                    o.BatchingOptions.QueueLimit = WaitingLogLines;
                })
                .CreateLogger();
            return host.UseSerilog();
        }
    }
}
