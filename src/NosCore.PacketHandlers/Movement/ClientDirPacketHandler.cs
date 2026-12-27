//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Movement
{
    public class ClientDirPacketHandler(ILogger<ClientDirPacketHandler> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        : PacketHandler<ClientDirPacket>, IWorldPacketHandler
    {
        public override bool OwesAnAnswer => false;

        public override Task ExecuteAsync(ClientDirPacket dirpacket, ClientSession session)
        {
            IAliveEntity entity;
            switch (dirpacket.VisualType)
            {
                case VisualType.Player:
                    entity = session.Character;
                    break;
                default:
                    logger.LogWarning(logLanguage[LogLanguageKey.VISUALTYPE_UNKNOWN],
                        dirpacket.VisualType);
                    return Task.CompletedTask;
            }

            return entity.ChangeDirAsync(dirpacket.Direction);
        }
    }
}
