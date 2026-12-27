//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Miniland;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ClientPackets.Warehouse;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Warehouse
{
    public class StashEndPacketHandler : PacketHandler<StashEndPacket>, IWorldPacketHandler
    {
        public override bool OwesAnAnswer => false;

        public override Task ExecuteAsync(StashEndPacket packet, ClientSession clientSession)
        {
            if (clientSession.TryGetCharacter(out var character))
            {
                character.CloseWarehouse(WarehouseType.Warehouse);
                character.CloseWarehouse(WarehouseType.PetWarehouse);
            }

            return Task.CompletedTask;
        }
    }
}
