//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.ClientPackets.Inventory;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Inventory
{
    public class RemovePacketHandler(IPartnerEquipmentService partnerEquipmentService, IUnequipService unequipService)
        : PacketHandler<RemovePacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(RemovePacket removePacket, ClientSession clientSession) =>
            removePacket.Type != 0
                ? partnerEquipmentService.RemoveAsync(clientSession.Character, removePacket.InventorySlot, removePacket.Type)
                : unequipService.TakeOffAsync(clientSession, removePacket.InventorySlot);
    }
}
