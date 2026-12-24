//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Miniland;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.WarehouseService;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.PacketHandlers.Inventory
{
    public class ISortPacketHandler(IInventoryMoveService inventoryMoves, IPersonalWarehouseService personalWarehouse)
        : PacketHandler<ISortPacket>, IWorldPacketHandler
    {
        // An installed miniland object is found by its slot, so the miniland pocket is left as it is.
        private static readonly HashSet<PocketType> SortablePockets =
        [
            PocketType.Equipment, PocketType.Main, PocketType.Etc, PocketType.Specialist, PocketType.Costume,
            PocketType.Mount, PocketType.Raid, PocketType.Warehouse, PocketType.PartnerBackpack
        ];

        public override async Task ExecuteAsync(ISortPacket packet, ClientSession clientSession)
        {
            if (!SortablePockets.Contains(packet.PocketType))
            {
                return;
            }

            if (packet.Confirmed == null)
            {
                await clientSession.SendPacketAsync(new QnaiPacket
                {
                    YesPacket = new ISortPacket { PocketType = packet.PocketType, Confirmed = true },
                    Question = Game18NConstString.SortInventoryQuestion
                });
                return;
            }

            if (packet.Confirmed == false)
            {
                return;
            }

            if (packet.PocketType is PocketType.Warehouse or PocketType.PartnerBackpack)
            {
                await personalWarehouse.SortAsync(clientSession,
                    packet.PocketType == PocketType.Warehouse ? WarehouseType.Warehouse : WarehouseType.PetWarehouse);
                return;
            }

            var character = clientSession.Character;
            var pocket = packet.PocketType.ToNoscorePocketType();
            inventoryMoves.SortPocket(character, pocket);
            await clientSession.SendPacketAsync(character.Inventory.GeneratePocket(pocket));
            await clientSession.SendPacketsAsync(character.GenerateQuicklist());
        }
    }
}
