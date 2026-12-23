//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.BazaarService
{
    public class BazaarExpiryMonitor(IBazaarService bazaarService, TimeProvider time,
            ILogger<BazaarExpiryMonitor> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        : BackgroundService
    {
        private static readonly TimeSpan SweepInterval = TimeSpan.FromMinutes(1);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(SweepInterval, time);
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await bazaarService.RefreshMissedAsync();
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, logLanguage[LogLanguageKey.BAZAAR_REFRESH_ERROR]);
                }

                try
                {
                    await bazaarService.DeleteUncollectedAsync();
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, logLanguage[LogLanguageKey.BAZAAR_DELETE_ERROR]);
                }
            }
        }
    }
}
