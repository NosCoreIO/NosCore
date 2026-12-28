//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NosCore.Core;
using NosCore.Core.Configuration;
using NosCore.Core.Hosting;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.Act4RaidService;
using NosCore.GameObject.Services.BaseCampService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.FactionWarService;
using NosCore.GameObject.Services.MailService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.Networking;
using NosCore.Shared.Helpers;
using NosCore.Shared.I18N;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.WorldServer
{
    public class WorldServer(IOptions<WorldConfiguration> worldConfiguration, NetworkManager networkManager,
            ILogger<WorldServer> logger, IMapInstanceGeneratorService mapInstanceGeneratorService,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, Channel channel, IChannelHub channelHubClient,
            ISessionRegistry sessionRegistry, IPlayerActionLogService playerActionLog,
            ISessionReclaimService sessionReclaimService, IFactionWarService factionWarService, IBaseCampService baseCampService,
            IAct4RaidService act4RaidService, IParcelPostService parcelPost)
        : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await mapInstanceGeneratorService.InitializeAsync();
            await factionWarService.RestoreAsync();
            await baseCampService.RestoreAsync();

            StartupMemory.Release();
            logger.LogInformation(logLanguage[LogLanguageKey.SUCCESSFULLY_LOADED]);

            ConsoleHelper.AppendTitle($@" - Port : {worldConfiguration.Value.Port}");
            var connectTask = channelHubClient.BindUntilConnectedAsync(channel, sessionReclaimService.ReclaimAsync, logger, logLanguage,
                stoppingToken);
            var listenTask = networkManager.RunServerAsync(stoppingToken);
            // The master is pinged until the server stops, so a listener that failed is only noticed on its own.
            await await Task.WhenAny(connectTask, listenTask);
            await Task.WhenAll(connectTask, listenTask);
        }

        public override async Task StopAsync(CancellationToken cancellationToken)
        {
            try
            {
                await base.StopAsync(cancellationToken);
                logger.LogInformation(logLanguage[LogLanguageKey.SAVING_ALL]);
                await Task.WhenAll(sessionRegistry.StopRegistering().Select(LeaveAsync)).WaitAsync(cancellationToken);
                // A slow parcel notification must not keep the world from saving before shutdown.
                await Task.WhenAll(SaveWorldAsync(), parcelPost.RetryAsync(waitingOnly: true).WaitAsync(cancellationToken));
            }
            finally
            {
                await playerActionLog.FlushAsync();
            }
        }

        private async Task SaveWorldAsync()
        {
            await factionWarService.SaveAsync();
            await act4RaidService.StoreWinsAsync();
        }

        // Closing the listener leaves the players connected. Each one's disconnect saves them and tells their friends
        // and family through the master, whose link only closes after this server.
        private static async Task LeaveAsync(SessionInfo session)
        {
            await session.Disconnect();
            if (session.Sender is ClientSession client)
            {
                await client.Disconnected;
            }
        }
    }
}
