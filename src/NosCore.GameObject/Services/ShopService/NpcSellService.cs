//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Shop;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Audit;
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.GameObject.Services.ShopService
{
    public class NpcSellService(IInventoryService inventoryService, IOptions<WorldConfiguration> worldConfiguration, INpcDialogService npcDialogService,
            IMinilandService minilandService, IPlayerActionLogService playerActionLog)
        : INpcSellService
    {
        public async Task SellAsync(ClientSession session, NoscorePocketType pocket, short slot, short amount)
        {
            if (npcDialogService.FindOpenNpc(session.Character, NpcDialogWindow.Shop) == null)
            {
                return;
            }

            if (amount <= 0 || pocket.IsWorn())
            {
                return;
            }

            var inv = session.Character.Inventory.LoadBySlotAndType(slot, pocket);
            if ((inv == null) || (amount > inv.ItemInstance.Amount)
                || minilandService.IsInstalled(session.Character.CharacterId, inv))
            {
                return;
            }

            if (!inv.ItemInstance.Item.IsSoldable || inv.ItemInstance.IsActivated())
            {
                await session.SendPacketAsync(new SMemoiPacket
                {
                    Type = SMemoType.FailNpc,
                    Message = Game18NConstString.ItemCanNotBeSold
                });
                return;
            }

            var price = inv.ItemInstance.Item.ItemType == ItemType.Sell ? inv.ItemInstance.Item.Price
                : inv.ItemInstance.Item.Price / 20;

            if (price < 0 || price > long.MaxValue / amount)
            {
                return;
            }

            var totalPrice = price * amount;

            if (session.Character.Gold + totalPrice > worldConfiguration.Value.MaxGoldAmount)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CantSoldMaxGold));
                return;
            }

            session.Character.Gold += totalPrice;
            playerActionLog.Record(session.Character, PlayerAction.OfItem(PlayerActionType.NpcShopSold, inv.ItemInstance, amount)
                with { Gold = totalPrice });

            await session.SendPacketAsync(new SMemoiPacket
            {
                Type = SMemoType.SuccessPlayer,
                Message = Game18NConstString.TradeSuccessfull
            });

            var remaining = inventoryService.RemoveItemAmountFromInventory(session.Character, amount, inv.ItemInstanceId);
            await session.SendPacketAsync(session.Character.GenerateGold());
            await session.SendPacketAsync(remaining.GeneratePocketChange(inv.Type.ToPocketType(), inv.Slot));
        }
    }
}
