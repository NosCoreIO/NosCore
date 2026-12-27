//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.GroupService;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Group
{
    public class PjoinPacketHandler(ILogger<PjoinPacketHandler> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            ISessionRegistry sessionRegistry, IGroupInviteService groupInviteService,
            IReturnPointShareService returnPointShareService)
        : PacketHandler<PjoinPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(PjoinPacket pjoinPacket, ClientSession clientSession)
        {
            var character = clientSession.Character;
            if (pjoinPacket.RequestType == GroupRequestType.Sharing)
            {
                await returnPointShareService.ShareAsync(character);
                return;
            }

            if (!sessionRegistry.TryGetCharacter(s => s.VisualId == pjoinPacket.CharacterId, out var target))
            {
                logger.LogWarning(logLanguage[LogLanguageKey.UNABLE_TO_REQUEST_GROUP]);
                return;
            }

            switch (pjoinPacket.RequestType)
            {
                case GroupRequestType.Requested:
                case GroupRequestType.Invited:
                    await groupInviteService.InviteAsync(character, target);
                    break;
                case GroupRequestType.Accepted:
                    await groupInviteService.AcceptAsync(character, target);
                    break;
                case GroupRequestType.Declined:
                    await groupInviteService.DeclineAsync(character, target);
                    break;
                case GroupRequestType.AcceptedShare:
                    await returnPointShareService.AcceptAsync(character, target);
                    break;
                case GroupRequestType.DeclinedShare:
                    await returnPointShareService.DeclineAsync(character, target);
                    break;
                default:
                    logger.LogWarning(logLanguage[LogLanguageKey.GROUPREQUESTTYPE_UNKNOWN]);
                    break;
            }
        }
    }
}
