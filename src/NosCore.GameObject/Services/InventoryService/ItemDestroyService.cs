//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Audit;
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.GameObject.Services.InventoryService
{
    public class ItemDestroyService(IInventoryService inventoryService, IMinilandService minilandService,
        IPlayerActionLogService playerActionLog) : IItemDestroyService
    {
        public async Task DestroyAsync(ClientSession clientSession, PocketType pocketType, byte slot, RequestDeletionType? option)
        {
            var character = clientSession.Character;
            if (character.Inventory.LoadBySlotAndType(slot, (NoscorePocketType)pocketType) is { } held
                && minilandService.IsInstalled(character.CharacterId, held))
            {
                return;
            }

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
                    if (character.Inventory.LoadBySlotAndType(slot, (NoscorePocketType)pocketType) is { } destroyed)
                    {
                        playerActionLog.Record(character, PlayerAction.OfItem(PlayerActionType.ItemDestroyed,
                            destroyed.ItemInstance, destroyed.ItemInstance.Amount));
                    }

                    var item = inventoryService.DeleteFromTypeAndSlot(clientSession.Character,
                        (NoscorePocketType)pocketType, slot);
                    await clientSession.SendPacketAsync(item.GeneratePocketChange(pocketType, slot));
                    break;
                default:
                    return;
            }
        }
    }
}
