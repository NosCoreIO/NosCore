//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.InventoryService
{
    public class ItemDestroyService : IItemDestroyService
    {
        public async Task DestroyAsync(ClientSession clientSession, PocketType pocketType, byte slot, RequestDeletionType? option)
        {
            switch (option)
            {
                case null:
                    await clientSession.SendPacketAsync(
                        new DlgiPacket
                        {
                            YesPacket = new BiPacket
                            {
                                PocketType = pocketType,
                                Slot = slot,
                                Option = RequestDeletionType.Requested
                            },
                            NoPacket = new BiPacket
                            {
                                PocketType = pocketType,
                                Slot = slot,
                                Option = RequestDeletionType.Declined
                            },
                            Question = Game18NConstString.ItemWillDestroy
                        });
                    break;

                case RequestDeletionType.Requested:
                    await clientSession.SendPacketAsync(
                        new DlgiPacket
                        {
                            YesPacket = new BiPacket
                            {
                                PocketType = pocketType,
                                Slot = slot,
                                Option = RequestDeletionType.Confirmed
                            },
                            NoPacket = new BiPacket
                            {
                                PocketType = pocketType,
                                Slot = slot,
                                Option = RequestDeletionType.Declined
                            },
                            Question = Game18NConstString.AskDestroyItem
                        });
                    break;

                case RequestDeletionType.Confirmed:
                    var item = clientSession.Character.InventoryService.DeleteFromTypeAndSlot(
                        (NoscorePocketType)pocketType, slot);
                    await clientSession.SendPacketAsync(item.GeneratePocketChange(pocketType, slot));
                    break;
                default:
                    return;
            }
        }
    }
}
