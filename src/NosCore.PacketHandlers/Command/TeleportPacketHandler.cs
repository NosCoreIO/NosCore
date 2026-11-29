//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.CommandPackets;
using NosCore.GameObject.Infastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    public class TeleportPacketHandler(IMapChangeService mapChangeService, ISessionRegistry sessionRegistry)
        : PacketHandler<TeleportPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(TeleportPacket teleportPacket, ClientSession session)
        {
            if (!short.TryParse(teleportPacket.TeleportArgument, out var mapId))
            {
                if (sessionRegistry.TryGetCharacter(s => s.Name == teleportPacket.TeleportArgument, out var targetSession))
                {
                    return mapChangeService.ChangeMapInstanceAsync(session, targetSession.MapInstanceId, targetSession.PositionX,
                        targetSession.PositionY);
                }

                return session.SendPacketAsync(new InfoiPacket { Message = Game18NConstString.PlayerIsNotLoggedIn });
            }

            return mapChangeService.ChangeMapAsync(session, mapId, teleportPacket.MapX, teleportPacket.MapY);
        }
    }
}
