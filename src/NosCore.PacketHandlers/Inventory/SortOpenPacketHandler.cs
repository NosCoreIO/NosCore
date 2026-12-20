//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;

namespace NosCore.PacketHandlers.Inventory
{
    public class SortOpenPacketHandler(IInventoryService inventoryService) : PacketHandler<SortOpenPacket>, IWorldPacketHandler
    {
        private static readonly NoscorePocketType[] SortedPockets =
            [NoscorePocketType.Specialist, NoscorePocketType.Costume];

        public override async Task ExecuteAsync(SortOpenPacket packet, ClientSession clientSession)
        {
            var inventory = clientSession.Character.Inventory;
            foreach (var pocket in SortedPockets)
            {
                inventoryService.SortPocket(clientSession.Character, pocket);
                await clientSession.SendPacketAsync(new InvPacket
                {
                    Type = pocket.ToPocketType(),
                    IvnSubPackets = inventory.Select(s => s.Value)
                        .Where(i => i.Type == pocket)
                        .OrderBy(i => i.Slot)
                        .Select(item => item.ItemInstance.GenerateIvnSubPacket(pocket.ToPocketType(), item.Slot))
                        .ToList()
                });
            }
        }
    }
}
