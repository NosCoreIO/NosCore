//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.Data.CommandPackets;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    public class TeleportPacketHandler(IMapChangeService mapChangeService, ISessionRegistry sessionRegistry,
            IMapInstanceAccessorService mapInstances, IRandomProvider random)
        : PacketHandler<TeleportPacket>, IWorldPacketHandler
    {
        private const int CellAttempts = 100;

        public override Task ExecuteAsync(TeleportPacket teleportPacket, ClientSession session)
        {
            if (!short.TryParse(teleportPacket.TeleportArgument, out var mapId))
            {
                if (sessionRegistry.TryGetCharacter(s => s.Name == teleportPacket.TeleportArgument, out var targetSession))
                {
                    return mapChangeService.ChangeMapInstanceAsync(session, targetSession.MapInstanceId, targetSession.PositionX,
                        targetSession.PositionY);
                }

                return session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.PlayerIsNotLoggedIn));
            }

            if (mapInstances.GetBaseMapById(mapId) is not { } destination)
            {
                return session.CannotFindAsync(mapId);
            }

            var x = teleportPacket.MapX ?? session.Character.MapX;
            var y = teleportPacket.MapY ?? session.Character.MapY;
            if (!destination.Map.IsWalkable(x, y))
            {
                if (teleportPacket.MapX != null || destination.Map.RandomWalkableCell(random, CellAttempts) is not { } cell)
                {
                    return session.CannotFindAsync($"({x},{y})");
                }

                (x, y) = cell;
            }

            return mapChangeService.ChangeMapAsync(session, mapId, x, y);
        }
    }
}
