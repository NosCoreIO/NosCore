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
    private readonly PeriodicTimer _timer = new(TimeSpan.FromMinutes(1), time);

    public override void Dispose()
    {
        _timer.Dispose();
        base.Dispose();
        GC.SuppressFinalize(this);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Never right at the start: the channels that show the news come back first.
        while (await _timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await familyProgression.CloseRankingMonthIfDueAsync(clock.GetCurrentInstant());
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, logLanguage[LogLanguageKey.FAMILY_RANKING_ERROR]);
            }
        }
    }
}
