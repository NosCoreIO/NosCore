//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Miniland;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.WarehouseService;
using NosCore.Packets.ClientPackets.Warehouse;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Warehouse
{
    public class ReposPacketHandler(IPersonalWarehouseService warehouseService) : PacketHandler<ReposPacket>,
        IWorldPacketHandler
    {
        public override Task ExecuteAsync(ReposPacket packet, ClientSession clientSession) =>
            warehouseService.MoveAsync(clientSession,
                packet.PartnerBackpack ? WarehouseType.PetWarehouse : WarehouseType.Warehouse,
                packet.OldSlot, packet.Amount, packet.NewSlot);
    }
}
