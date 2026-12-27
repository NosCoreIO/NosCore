//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.DropRarityService;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using NosCore.Algorithm.DignityService;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.TransferService;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Data.Enumerations.Audit;
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.GameObject.Services.ShopService
{
    public sealed class ShopPurchaseService(IInventoryService inventoryService, IOptions<WorldConfiguration> worldConfiguration,
        IItemGenerationService itemProvider, IDignityService dignityService, IMinilandService minilandService,
        IRandomProvider random, ITransferService transferService, ISessionRegistry sessionRegistry,
        IPlayerActionLogService playerActionLog, IDropRarityService dropRarityService)
        : IShopPurchaseService
    {
        public async Task BuyAsync(PlayerComponentBundle characterEntity, Shop shop, short slot, short amount)
        {
            if (amount <= 0)
            {
                return;
            }

            var item = shop.ShopItems.Values.FirstOrDefault(it => it.Slot == slot);
            if (item == null || amount > item.Amount)
            {
                await TellStockChangedAsync(characterEntity, shop, item);
                return;
            }

            var percent = shop.OwnerCharacter == null ? dignityService.GetShopPriceMultiplier(characterEntity.DignityIcon,
                characterEntity.MapInstance.IsAct4) : 1;
            var itemPrice = item.GetUnitPrice(percent);
            if (itemPrice < 0 || itemPrice > long.MaxValue / amount)
            {
                return;
            }
            var price = itemPrice * amount;

            var itemReputPrice = item.Price == null ? item.ItemInstance.Item.ReputPrice : 0;
            if (itemReputPrice < 0 || itemReputPrice > long.MaxValue / amount)
            {
                return;
            }
            var reputprice = itemReputPrice * amount;

            if ((reputprice == 0) && !await characterEntity.CanPayAsync(price,
                    new SMemoiPacket { Type = SMemoType.FailNpc, Message = Game18NConstString.NotEnoughGold5 }))
            {
                return;
            }

            if (reputprice > characterEntity.Reputation)
            {
                await characterEntity.SendPacketAsync(new SMemoiPacket
                {
                    Type = SMemoType.FailNpc,
                    Message = Game18NConstString.ReputationNotHighEnough
                });
                return;
            }

            if (shop.OwnerCharacter is { } owner)
            {
                await BuyFromPlayerShopAsync(characterEntity, shop, owner, slot, amount, price);
                return;
            }

            var bought = item.ItemInstance.Item.Type is NoscorePocketType.Main or NoscorePocketType.Etc
                ? [itemProvider.Create(item.ItemInstance.ItemVNum, amount)]
                : Enumerable.Range(0, amount).Select(_ => reputprice > 0 && item.ItemInstance.Item.Type == NoscorePocketType.Equipment
                    ? itemProvider.Create(item.ItemInstance.ItemVNum, 1, RollReputationRarity())
                    : itemProvider.Create(item.ItemInstance.ItemVNum, 1)).ToList();
            var placed = inventoryService.PlaceItems(characterEntity, bought
                .Select(it => InventoryItemInstance.Create(it, characterEntity.CharacterId)).ToList());
            var inv = placed?.Select(p => p.Stack).Distinct().ToList();

            if (placed != null && inv?.Count > 0)
            {
                inv.ForEach(it => it.CharacterId = characterEntity.CharacterId);
                foreach (var action in PlayerAction.OfPlaced(PlayerActionType.NpcShopBought, placed,
                             gold: reputprice == 0 ? price : null))
                {
                    playerActionLog.Record(characterEntity, action);
                }

                if (reputprice == 0)
                {
                    await characterEntity.SpendGoldAsync(price);
                }
                else
                {
                    var shownBefore = characterEntity.ShownIcon;
                    characterEntity.Reputation -= reputprice;
                    await characterEntity.SendPacketAsync(characterEntity.GenerateFd());
                    await characterEntity.SendPacketAsync(characterEntity.GenerateSayi(SayColorType.Red, Game18NConstString.ReputationReduced,
                        4, reputprice));
                    await characterEntity.ShowIconChangeAsync(shownBefore);
                }

                await characterEntity.SendPacketsAsync(inv.Select(invItem => invItem.GeneratePocketChange(invItem.Type.ToPocketType(), invItem.Slot)));
                await characterEntity.SendPacketAsync(new SMemoiPacket
                {
                    Type = SMemoType.SuccessNpc,
                    Message = Game18NConstString.TradeSuccessfull
                });
            }
            else
            {
                await characterEntity.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotEnoughSpace));
            }
        }

        // The list a buyer looks at is the one sent when they opened it, and others buy from the same shop meanwhile.
        private static async Task TellStockChangedAsync(PlayerComponentBundle buyer, Shop shop, ShopItem? item)
        {
            if (shop.OwnerCharacter is not { } owner)
            {
                return;
            }

            await buyer.SendPacketAsync(new SMemoiPacket
            {
                Type = SMemoType.FailPlayer,
                Message = item == null || shop.IsClosed ? Game18NConstString.ItemAlreadySold : Game18NConstString.RemainingItemInsuficiant
            });
            if (!shop.IsClosed)
            {
                await buyer.SendPacketAsync(owner.GenerateNInv(shop, 1, 0));
            }
        }

        private sbyte RollReputationRarity() =>
            dropRarityService.GetReputationShopRarity(random.Next(0, dropRarityService.ReputationShopRollRange));

        // The sale is written for both characters at once, so neither can keep both the item and the gold
        // when the other is saved and the channel stops before it is.
        private async Task BuyFromPlayerShopAsync(PlayerComponentBundle buyer, Shop shop, PlayerComponentBundle owner, short slot,
            short amount, long price)
        {
            if (owner.CharacterId == buyer.CharacterId
                || sessionRegistry.GetSessionByCharacterId(owner.CharacterId) is not { } ownerSession)
            {
                return;
            }

            // The owner's turn keeps other buyers and the owner's own packets out until the sale is stored. The map goes
            // on meanwhile, so a blow may close the shop during the sale, which then still goes through.
            await ownerSession.TryWithPartnerAsync(() => SellAsync(buyer, shop, owner, slot, amount, price));
        }

        private async Task SellAsync(PlayerComponentBundle buyer, Shop shop, PlayerComponentBundle owner, short slot,
            short amount, long price)
        {
            IPacket? failure = null;
            var closed = false;
            var stockChanged = false;
            SellListSubPacket? soldLine = null;
            List<KeyValuePair<long, IvnPacket>>? changes = null;
            var item = shop.ShopItems.Values.FirstOrDefault(it => it.Slot == slot);
            if (shop.IsClosed)
            {
                await TellStockChangedAsync(buyer, shop, item);
                return;
            }

            if (item?.ItemInstance == null || amount > item.Amount)
            {
                stockChanged = true;
            }
            else if (price > buyer.Gold)
            {
                failure = new SMemoiPacket { Type = SMemoType.FailNpc, Message = Game18NConstString.NotEnoughGold5 };
            }
            else if (price + owner.Gold > worldConfiguration.Value.MaxGoldAmount)
            {
                failure = new SMemoiPacket { Type = SMemoType.FailPlayer, Message = Game18NConstString.TradeFailedMaxMoney };
            }
            else if (!owner.Inventory.TryGetValue(item.ItemInstance.Id, out var live)
                || live.ItemInstance == null || live.ItemInstance.ItemVNum != item.ItemInstance.ItemVNum
                || live.ItemInstance.Amount < amount || minilandService.IsInstalled(owner.CharacterId, live))
            {
                return;
            }
            else
            {
                changes = await transferService.TransferAsync(
                    buyer, new TransferOffer(price, 0, new Dictionary<InventoryItemInstance, short>()),
                    owner, new TransferOffer(0, 0, new Dictionary<InventoryItemInstance, short> { [live] = amount }));
                if (changes == null)
                {
                    if (inventoryService.GetFreeSlot(buyer, live.Type) == null)
                    {
                        failure = I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotEnoughSpace);
                    }
                }
                else
                {
                    shop.Sell += price;
                    item.Amount = (short)((item.Amount ?? 0) - amount);
                    soldLine = new SellListSubPacket { Slot = item.Slot, Amount = amount, SellAmount = item.Amount ?? 0 };
                    if (item.Amount <= 0)
                    {
                        shop.ShopItems.TryRemove(item.Slot, out _);
                    }

                    playerActionLog.Record(buyer, PlayerAction.OfItem(PlayerActionType.PlayerShopBought, live.ItemInstance, amount)
                        with { OtherCharacterId = owner.CharacterId, Gold = price });

                    if (shop.ShopItems.IsEmpty && !shop.IsClosed)
                    {
                        owner.CloseShop(shop);
                        closed = true;
                    }
                }
            }

            if (stockChanged)
            {
                await TellStockChangedAsync(buyer, shop, item);
                return;
            }

            if (failure != null)
            {
                await buyer.SendPacketAsync(failure);
                return;
            }

            if (changes == null)
            {
                return;
            }

            await owner.SendPacketsAsync(changes.Where(c => c.Key == owner.VisualId).Select(c => c.Value));
            await owner.SendPacketAsync(owner.GenerateGold());
            await owner.SendPacketAsync(new SellListPacket { ValueSold = shop.Sell, SellListSubPacket = [soldLine] });
            if (closed)
            {
                await owner.SendShopClosedAsync();
            }
            else if (!shop.IsClosed)
            {
                await buyer.SendPacketAsync(owner.GenerateNInv(shop, 1, 0));
            }

            await buyer.SendPacketsAsync(changes.Where(c => c.Key == buyer.VisualId).Select(c => c.Value));
            await buyer.SendPacketAsync(new SMemoiPacket
            {
                Type = SMemoType.SuccessNpc,
                Message = Game18NConstString.TradeSuccessfull
            });
            await buyer.SendPacketAsync(buyer.GenerateGold());
        }
    }
}
