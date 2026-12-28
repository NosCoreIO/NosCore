//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Messaging.ScheduledJobs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Shared.I18N;
using System.Linq;
using System.Threading.Tasks;
using Wolverine;

namespace NosCore.GameObject.InterChannelCommunication;

// A master that restarted, or that lost sight of this channel, holds none of its accounts. Each
// session still holding one claims it again, so a second login is still refused and friends,
// whispers and the mall still find it. A session whose account was taken elsewhere meanwhile is closed.
public sealed class SessionReclaimService(ISessionRegistry sessionRegistry, IMessageBus bus, IPubSubHub pubSubHub,
        ILogger<SessionReclaimService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    : ISessionReclaimService, ISingletonService
{
    // All at once: the master gives a restart only a few seconds before it lets these accounts in elsewhere.
    public async Task ReclaimAsync()
    {
        try
        {
            await Task.WhenAll(sessionRegistry.GetAllSessions().ToList().Select(ReclaimAsync));
        }
        finally
        {
            // A player may have come and gone on another channel meanwhile; saving finds and closes the session left here.
            await bus.PublishAsync(new SaveAllSessionsMessage());
        }
    }

    private async Task ReclaimAsync(SessionInfo session)
    {
        if (session.Sender is not ClientSession { HasAccount: true } client)
        {
            return;
        }

        var subscriber = SubscriberOf(client);
        if (!await client.Auth.ReclaimAsync(subscriber))
        {
            logger.LogWarning(logLanguage[LogLanguageKey.ACCOUNT_RECLAIM_REFUSED], client.Account.Name);
            await session.Disconnect();
            return;
        }

        // The master could not accept an option change while it had no claim. Send the latest
        // settings under the packet lock so a later change cannot be overwritten by this one.
        if (client.Auth.HasClaim && subscriber.ConnectedCharacter is { } sent
            && client.PlayedCharacter is { } current && current.Id == sent.Id
            && (current.FriendRequestBlocked != sent.FriendRequestBlocked || current.WhisperBlocked != sent.WhisperBlocked))
        {
            if (!await UpdateOptionsAsync(client, sent.Id) && client.Auth.HasClaim && client.PlayedCharacter?.Id == sent.Id)
            {
                logger.LogWarning(logLanguage[LogLanguageKey.GAME_OPTION_RECOVERY_FAILED], sent.Id);
                await session.Disconnect();
            }
        }
    }

    private async Task<bool> UpdateOptionsAsync(ClientSession client, long characterId)
    {
        using var packets = await client.PacketLock.AcquireUnlessHeldAsync();
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var update = SubscriberOf(client);
            if (!client.Auth.HasClaim || update.ConnectedCharacter?.Id != characterId)
            {
                return true;
            }

            try
            {
                return await pubSubHub.SubscribeAsync(update);
            }
            catch (MasterUnavailableException)
            {
                // Retry the same settings once. Failing the whole binding would drop everyone else's claims.
            }
        }

        return false;
    }

    private static Subscriber SubscriberOf(ClientSession session) => new()
    {
        Id = session.SessionId,
        Registration = session.Auth.Registration,
        Name = session.Account.Name,
        Language = session.Account.Language,
        ConnectedCharacter = session.PlayedCharacter,
    };
}
