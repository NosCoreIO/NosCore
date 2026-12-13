//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.ClientPackets.Inventory;

namespace NosCore.PacketHandlers.Inventory
{
    // A partner specialist card double-clicked in the card inventory while a partner is shown in the character window.
    public class WearPcPacketHandler(IPartnerEquipmentService partnerEquipmentService)
        : PacketHandler<WearPcPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(WearPcPacket packet, ClientSession session) =>
            partnerEquipmentService.WearAsync(session.Character, NoscorePocketType.Specialist, packet.InventorySlot, packet.PartnerSlot);
    }
}
