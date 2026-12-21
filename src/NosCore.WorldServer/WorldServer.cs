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
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.SaveService;
using NosCore.Networking;
using NosCore.Shared.Helpers;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.WorldServer
{
    public class WorldServer(IOptions<WorldConfiguration> worldConfiguration, NetworkManager networkManager,
            ILogger<WorldServer> logger, IMapInstanceGeneratorService mapInstanceGeneratorService,
            ISaveService saveService,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, Channel channel, IChannelHub channelHubClient,
            ISessionRegistry sessionRegistry, IPubSubHub pubSubHub)
        : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await mapInstanceGeneratorService.InitializeAsync();
            logger.LogInformation(logLanguage[LogLanguageKey.SUCCESSFULLY_LOADED]);

            ConsoleHelper.AppendTitle($@" - Port : {worldConfiguration.Value.Port}");
            var connectTask = channelHubClient.BindUntilConnectedAsync(channel, logger, logLanguage, PublishSessionsAsync);
            await Task.WhenAny(connectTask, networkManager.RunServerAsync(stoppingToken));
        }

        // The master drops the accounts of a channel it forgets, so the sessions that survived are
        // published again once the channel is back: discovery, remote kicks and the double login claim
        // all read them from the master.
        private async Task PublishSessionsAsync()
        {
            List<Exception>? failures = null;
            foreach (var session in sessionRegistry.GetSessions(session => session.HasAccount))
            {
                try
                {
                    await pubSubHub.SubscribeAsync(SubscriberOf(session));
                }
                catch (Exception exception)
                {
                    (failures ??= []).Add(exception);
                }
            }

            if (failures != null)
            {
                throw new AggregateException("Some live sessions could not be published on the master server.", failures);
            }
        }

        private static Subscriber SubscriberOf(ClientSession session)
        {
            var subscriber = new Subscriber
            {
                Id = session.SessionId,
                Name = session.Account.Name,
                Language = session.Account.Language,
            };

            if (session.TryGetCharacter(out var character))
            {
                subscriber.ConnectedCharacter = new Data.WebApi.Character
                {
                    Id = character.CharacterId,
                    Name = character.Name,
                    FriendRequestBlocked = character.FriendRequestBlocked,
                    WhisperBlocked = character.WhisperBlocked,
                };
            }

            return subscriber;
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
                await base.StopAsync(cancellationToken);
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
