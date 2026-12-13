//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Inventory
{
    public class WearPacketHandler(IPartnerEquipmentService partnerEquipmentService, IItemUseService itemUse)
        : PacketHandler<WearPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(WearPacket wearPacket, ClientSession clientSession)
        {
            if (wearPacket.PartnerSlot != 0)
            {
                return partnerEquipmentService.WearAsync(clientSession.Character, NoscorePocketType.Equipment, wearPacket.InventorySlot,
                    wearPacket.PartnerSlot);
            }

            return itemUse.UseAsync(clientSession, new UseItemPacket
            {
                Slot = wearPacket.InventorySlot,
                Type = PocketType.Equipment
            });
        }
    }
}
