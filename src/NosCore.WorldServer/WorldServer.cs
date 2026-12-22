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
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.GameObject.Services.SaveService;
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
            ISaveService saveService,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, Channel channel, IChannelHub channelHubClient,
            ISessionRegistry sessionRegistry, IPlayerActionLogService playerActionLog,
            ISessionReclaimService sessionReclaimService)
        : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await mapInstanceGeneratorService.InitializeAsync();
            logger.LogInformation(logLanguage[LogLanguageKey.SUCCESSFULLY_LOADED]);

            ConsoleHelper.AppendTitle($@" - Port : {worldConfiguration.Value.Port}");
            var connectTask = channelHubClient.BindUntilConnectedAsync(channel, sessionReclaimService.ReclaimAsync, logger, logLanguage,
                stoppingToken);
            await Task.WhenAny(connectTask, networkManager.RunServerAsync(stoppingToken));
        }

        public override async Task StopAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation(logLanguage[LogLanguageKey.SAVING_ALL]);
            try
            {
                await Task.WhenAll(sessionRegistry.GetSessions().Select(session => SaveOnStopAsync(session, cancellationToken)));
            }
            finally
            {
                await playerActionLog.FlushAsync();
                try
                {
                    await base.StopAsync(cancellationToken);
                }
                finally
                {
                    // Packets still running while the sockets close can record actions after the first flush.
                    await playerActionLog.FlushAsync();
                }
            }
        }

        // A packet still running when the host gives up waiting keeps its session unsaved here;
        // its disconnect saves it once the packet ends.
        private async Task SaveOnStopAsync(ClientSession session, CancellationToken cancellationToken)
        {
            try
            {
                await saveService.SaveIfLiveAsync(session, cancellationToken);
            }
            catch (OperationCanceledException)
            {
            }
        }
    }
}
