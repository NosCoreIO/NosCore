//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.GameObject.Infrastructure;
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
public sealed class SessionReclaimService(ISessionRegistry sessionRegistry, IMessageBus bus,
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
        if (session.Sender is not ClientSession { HasAccount: true } client
            || await client.Auth.ReclaimAsync(SubscriberOf(client)))
        {
            return;
        }

        logger.LogWarning(logLanguage[LogLanguageKey.ACCOUNT_RECLAIM_REFUSED], client.Account.Name);
        await session.Disconnect();
    }

    private static Subscriber SubscriberOf(ClientSession session) => new()
    {
        Id = session.SessionId,
        Name = session.Account.Name,
        Language = session.Account.Language,
        ConnectedCharacter = session.HasSelectedCharacter
            ? new Character
            {
                Id = session.Character.CharacterId,
                Name = session.Character.Name,
                FriendRequestBlocked = session.Character.FriendRequestBlocked,
                WhisperBlocked = session.Character.WhisperBlocked,
            }
            : null,
    };
}
