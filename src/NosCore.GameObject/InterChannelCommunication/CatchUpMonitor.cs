//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.Shared.I18N;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.InterChannelCommunication;

public class CatchUpMonitor(MasterClientList masterClientList, IPubSubHub pubSubHub, IClock clock, TimeProvider time,
        ILogger<CatchUpMonitor> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    : BackgroundService
{
    private static readonly TimeSpan SweepInterval = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(SweepInterval, time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await SweepAsync();
        }
    }

    public async Task SweepAsync()
    {
        if (!masterClientList.TryStartCatchUp(clock.GetCurrentInstant(), out var friendsOnly))
        {
            return;
        }

        try
        {
            await pubSubHub.SendMessageAsync(new CatchUpData { FriendsOnly = friendsOnly });
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, logLanguage[LogLanguageKey.CATCH_UP_ANNOUNCEMENT_FAILED]);
            if (friendsOnly)
            {
                masterClientList.SignOutsReported(clock.GetCurrentInstant());
            }
            else
            {
                masterClientList.PlayersReturned(clock.GetCurrentInstant());
            }
        }
    }
}
