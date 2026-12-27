//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.GameObject.Infrastructure;
using NosCore.Networking.Resource;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Interfaces;
using NosCore.Shared.I18N;
using System.Threading.Tasks;

namespace NosCore.GameObject.Networking
{
    // A map, party or raid team. What goes out to it while a member's request is handled answers that member too.
    public sealed class PlayerGroup(ILogger<SessionGroup> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        : SessionGroup(logger, logLanguage), ISessionGroup
    {
        Task ISessionGroup.Broadcast(IPacket[] packetDefinitions)
        {
            RequestInProgress.SentToGroup(packetDefinitions, null);
            return Broadcast(packetDefinitions);
        }

        Task ISessionGroup.Broadcast(IPacket[] packetDefinitions, ISessionMatcher sessionMatcher)
        {
            RequestInProgress.SentToGroup(packetDefinitions, sessionMatcher);
            return Broadcast(packetDefinitions, sessionMatcher);
        }
    }
}
