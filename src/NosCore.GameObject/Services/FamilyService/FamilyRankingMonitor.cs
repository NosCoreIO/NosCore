//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.FamilyService;

public class FamilyRankingMonitor(IFamilyProgressionService familyProgression, IClock clock, TimeProvider time,
        ILogger<FamilyRankingMonitor> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(CheckInterval, time);
        do
        {
            try
            {
                await familyProgression.CloseRankingMonthIfDueAsync(clock.GetCurrentInstant());
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, logLanguage[LogLanguageKey.FAMILY_RANKING_ERROR]);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
