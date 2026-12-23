//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Wolverine;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Messaging
{
    // Hosted service that publishes a fresh instance of TMessage every Interval. Use one registration
    // per recurring job — Wolverine handles the actual handler dispatch, retries, and tracing.
    public sealed class RecurringMessagePublisher<TMessage>(
        IMessageBus bus,
        ILogger<RecurringMessagePublisher<TMessage>> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
        TimeProvider time, TimeSpan interval) : BackgroundService where TMessage : IRecurringMessage, new()
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(interval, time);
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await bus.PublishAsync(new TMessage());
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, logLanguage[LogLanguageKey.RECURRING_PUBLISH_FAILED], typeof(TMessage).Name);
                }
            }
        }
    }

    public static class RecurringMessageRegistration
    {
        public static IServiceCollection AddRecurringMessage<TMessage>(this IServiceCollection services, TimeSpan interval)
            where TMessage : IRecurringMessage, new() =>
            services.AddHostedService(sp => ActivatorUtilities.CreateInstance<RecurringMessagePublisher<TMessage>>(sp, interval));
    }
}
