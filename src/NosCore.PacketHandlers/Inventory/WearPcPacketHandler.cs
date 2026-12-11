//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Infastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.ClientPackets.Inventory;

namespace NosCore.PacketHandlers.Inventory
{
    public class WearPcPacketHandler(IPartnerEquipmentService partnerEquipmentService)
        : PacketHandler<WearPcPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(WearPcPacket packet, ClientSession session) =>
            partnerEquipmentService.WearAsync(session.Character, packet.InventorySlot, packet.PartnerSlot);
    }
}
