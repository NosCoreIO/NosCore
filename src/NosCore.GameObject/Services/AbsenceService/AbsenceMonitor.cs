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

namespace NosCore.GameObject.Services.AbsenceService;

public class AbsenceMonitor(IAbsenceService absenceService, TimeProvider time, ILogger<AbsenceMonitor> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    : BackgroundService
{
    private static readonly TimeSpan SweepInterval = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(SweepInterval, time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await absenceService.AnnounceOverdueAsync();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, logLanguage[LogLanguageKey.ABSENCE_ANNOUNCEMENT_FAILED]);
            }
        }
    }
}
