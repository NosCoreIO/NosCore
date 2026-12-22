//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NosCore.Algorithm.BazaarFeeService;
using NosCore.Core.Configuration;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Bazaar;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Audit;
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.GameObject.Services.BazaarService
{
    public interface IBazaarTradeService
    {
        Task ListAsync(ClientSession session, CRegPacket listing);

        Task BuyAsync(ClientSession session, CBuyPacket purchase);

        Task ClaimAsync(ClientSession session, CScalcPacket claim);

        Task ChangePriceAsync(ClientSession session, CModPacket change);
    }

    // The channel side of a trade: reserve on the master, compensate when the master cannot be
    // reached or the channel cannot apply the answer, otherwise apply and settle.
    public class BazaarTradeService(IInventoryService inventoryService, IOptions<WorldConfiguration> configuration, IBazaarHub bazaarHub,
            IDao<IItemInstanceDto?, Guid> itemInstanceDao, ISaveService saveService,
            ILogger<BazaarTradeService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            IShellOptionService shellOptionService, IBazaarFeeService bazaarFeeService,
            IItemGenerationService itemProvider, IPubSubHub pubSubHub, ISerializer packetSerializer,
            IBazaarListService bazaarList, IMinilandService minilandService, IPlayerActionLogService playerActionLog,
            IItemDeliveryService itemDelivery)
        : IBazaarTradeService
    {
        private enum TradeState
        {
            Unreachable,
            Refused,
            NotApplied,
            NotSaved,
            Settled
        }

        private async Task<(TradeState State, T? Answer)> TradeAsync<T>(ClientSession session, LogLanguageKey failure,
            Func<Guid, Task<T>> request, Func<T, bool> accepted, Func<T, Task<Func<Task>?>> apply)
        {
            var operationId = Guid.NewGuid();
            T answer;
            try
            {
                answer = await BazaarHubOperations.RequestAsync(() => request(operationId));
            }
            catch (MasterUnreachableException e)
            {
                logger.LogError(e, logLanguage[failure]);
                await bazaarHub.CompensateAsync(operationId, logger, logLanguage);
                return (TradeState.Unreachable, default);
            }

            if (!accepted(answer))
            {
                return (TradeState.Refused, answer);
            }

            if (await apply(answer) is not { } undo)
            {
                await bazaarHub.CompensateAsync(operationId, logger, logLanguage);
                return (TradeState.NotApplied, answer);
            }

            // Settled with a character the database still holds as before, the master's side would outlive
            // a channel that stops before its next save. Any save from here on records the operation with the
            // character, which is how the master settles it should this channel stop before it does.
            var character = session.Character;
            character.AppliedBazaarOperations = (character.AppliedBazaarOperations ?? []).Add(operationId);
            var saved = await saveService.SaveAsync(session);
            character.AppliedBazaarOperations = character.AppliedBazaarOperations?.Remove(operationId);
            if (!saved)
            {
                await undo();
                await bazaarHub.CompensateAsync(operationId, logger, logLanguage);
                return (TradeState.NotSaved, answer);
            }

            await bazaarHub.SettleAsync(operationId, logger, logLanguage);
            return (TradeState.Settled, answer);
        }

        public async Task ListAsync(ClientSession session, CRegPacket listing)
        {
            if (listing.Amount <= 0 || listing.Price < 0 || listing.Price > long.MaxValue / listing.Amount)
            {
                return;
            }

            var medal = session.Character.BazaarMedal;
            var price = listing.Price * listing.Amount;
            var tax = bazaarFeeService.GetListingFee(price, medal != null);
            if (session.Character.Gold < tax)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NoGoldToPayFee));
                return;
            }

            var pocket = listing.Inventory == 4 ? NoscorePocketType.Equipment : (NoscorePocketType)listing.Inventory;
            var bazar = session.Character.Inventory.LoadBySlotAndType(listing.Slot, pocket);
            if ((bazar?.ItemInstance == null) || !bazar.ItemInstance.Item.IsSoldable || bazar.ItemInstance.IsBound() || bazar.ItemInstance.IsActivated() ||
                (listing.Amount > bazar.ItemInstance.Amount) || minilandService.IsInstalled(session.Character.CharacterId, bazar))
            {
                return;
            }

            var maxPrice = medal == null ? bazaarFeeService.GetMaxPriceWithoutMedal() : configuration.Value.MaxGoldAmount;
            if (price > maxPrice)
            {
                await session.SendPacketAsync(I18NPackets.Modali(1, Game18NConstString.NotExceedMaxPrice, 4, maxPrice));
                return;
            }

            if (((medal == null) && (listing.Durability > BazaarListingDuration.OneDay))
                || listing.Durability.Hours() is not { } duration)
            {
                return;
            }

            // The listing gets its own instance holding the listed amount; the stack in the
            // inventory is only reduced once the master accepted the listing.
            var listed = (IItemInstance)bazar.ItemInstance.Clone();
            listed.Id = Guid.NewGuid();
            listed.Amount = listing.Amount;
            if (listed is WearableInstance)
            {
                if (!await BazaarHubOperations.CarryOptionsAsync(shellOptionService, itemInstanceDao, listed,
                        bazar.ItemInstance.Id))
                {
                    return;
                }
            }
            else if (await itemInstanceDao.TryInsertOrUpdateAsync(listed) == null)
            {
                return;
            }

            InventoryItemInstance? left = null;
            var (state, result) = await TradeAsync(session, LogLanguageKey.BAZAAR_ADD_ERROR,
                operationId => bazaarHub.AddBazaarAsync(new BazaarRequest
                {
                    OperationId = operationId,
                    ItemInstanceId = listed.Id,
                    CharacterId = session.Character.CharacterId,
                    CharacterName = session.Character.Name,
                    HasMedal = medal != null,
                    Price = listing.Price,
                    IsPackage = listing.IsPackage,
                    Duration = duration,
                    Amount = listing.Amount
                }),
                answer => answer == LanguageKey.OBJECT_IN_BAZAAR,
                _ =>
                {
                    if (!BazaarHubOperations.CanApply(session)
                        || !session.Character.Inventory.TryGetValue(bazar.ItemInstanceId, out var stack)
                        || (session.Character.Gold < tax)
                        || !session.Character.Inventory.TryConsume(stack, listing.Amount))
                    {
                        return Task.FromResult<Func<Task>?>(null);
                    }

                    left = session.Character.Inventory.ContainsKey(stack.ItemInstanceId) ? stack : null;
                    session.Character.Gold -= tax;
                    return Task.FromResult<Func<Task>?>(async () =>
                    {
                        session.Character.Gold += tax;
                        await itemDelivery.ReturnConsumedAsync(session.Character, stack, listing.Amount);
                    });
                });

            switch (state)
            {
                case TradeState.Unreachable:
                    _ = await itemInstanceDao.TryDeleteAsync(listed.Id);
                    break;

                case TradeState.Refused when result == LanguageKey.LIMIT_EXCEEDED:
                    _ = await itemInstanceDao.TryDeleteAsync(listed.Id);
                    await session.SendPacketAsync(I18NPackets.Modali(1, Game18NConstString.ListedMaxItemsNumber));
                    break;

                case TradeState.Settled:
                    playerActionLog.Record(session.Character, PlayerAction.OfItem(PlayerActionType.BazaarListed, bazar.ItemInstance, listing.Amount)
                        with { Gold = price });
                    await session.SendPacketAsync(left.GeneratePocketChange(
                        listing.Inventory == 4 ? PocketType.Equipment : (PocketType)listing.Inventory, listing.Slot));
                    await session.SendPacketAsync(session.Character.GenerateGold());
                    await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.ItemAddedToBazar));
                    await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ItemAddedToBazar));
                    await session.SendPacketAsync(new RCRegPacket { Type = VisualType.Player });
                    break;
            }
        }

        public async Task BuyAsync(ClientSession session, CBuyPacket purchase)
        {
            if (purchase.Amount <= 0)
            {
                return;
            }

            var bz = (await bazaarHub.GetBazaar(purchase.BazaarId, null, null, null, null, null, null, null, null)).FirstOrDefault();
            if ((bz?.BazaarItem == null) || (bz.ItemInstance == null) || (bz.BazaarItem.SellerId == session.Character.CharacterId)
                || (purchase.Price != bz.BazaarItem.Price) || (bz.ItemInstance.Amount < purchase.Amount))
            {
                await SendOfferUpdatedAsync(session);
                return;
            }

            if ((bz.BazaarItem.IsPackage && (bz.BazaarItem.Amount != purchase.Amount))
                || (purchase.Price > long.MaxValue / purchase.Amount))
            {
                return;
            }

            var price = bz.BazaarItem.Price * purchase.Amount;
            if (!inventoryService.CanAddItem(session.Character, bz.ItemInstance.ItemVNum))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NotEnoughSpace));
                return;
            }

            if (session.Character.Gold < price)
            {
                await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.InsufficientGoldAvailable));
                await session.SendPacketAsync(I18NPackets.Modali(1, Game18NConstString.InsufficientGoldAvailable));
                return;
            }

            // The bought amount is delivered from a copy taken now: once claimed, the listing only
            // holds what is left, or nothing at all. The copy is read from the database because the
            // listing crossed the bus as the base item type.
            var listedId = bz.ItemInstance.Id;
            var listed = await itemInstanceDao.FirstOrDefaultAsync(s => s.Id == listedId);
            if (listed == null)
            {
                await SendOfferUpdatedAsync(session);
                return;
            }

            var item = itemProvider.Convert(listed);
            item.Id = Guid.NewGuid();
            item.Amount = purchase.Amount;

            List<PlacedStack>? placed = null;
            var (state, _) = await TradeAsync(session, LogLanguageKey.BAZAAR_BUY_ERROR,
                operationId => bazaarHub.BuyBazaarAsync(operationId, purchase.BazaarId, purchase.Amount, purchase.Price,
                    session.Character.CharacterId),
                claimed => claimed,
                async _ =>
                {
                    if (!BazaarHubOperations.CanApply(session) || (session.Character.Gold < price)
                        || !await BazaarHubOperations.CarryOptionsAsync(shellOptionService, itemInstanceDao, item, listedId))
                    {
                        return null;
                    }

                    placed = inventoryService.PlaceItem(session.Character,
                        InventoryItemInstance.Create(item, session.Character.CharacterId));
                    if (placed is not { Count: > 0 })
                    {
                        await BazaarHubOperations.DropAsync(itemInstanceDao, item);
                        return null;
                    }

                    session.Character.Gold -= price;
                    return async () =>
                    {
                        session.Character.Gold += price;
                        await TakeBackAsync(session, placed, item);
                    };
                });

            switch (state)
            {
                case TradeState.Settled when placed is { Count: > 0 }:
                    foreach (var action in PlayerAction.OfPlaced(PlayerActionType.BazaarBought, placed, bz.BazaarItem.SellerId, price))
                    {
                        playerActionLog.Record(session.Character, action);
                    }

                    var newInv = placed.Select(p => p.Stack).ToList();
                    // The client asks for the list again by itself.
                    await session.SendPacketAsync(newInv.GeneratePocketChange());
                    await session.SendPacketAsync(session.Character.GenerateGold());
                    await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.BoughtItem,
                        2, bz.ItemInstance.ItemVNum.ToString(), purchase.Amount));
                    await session.SendPacketAsync(new RCBuyPacket(bz.SellerName ?? string.Empty)
                    {
                        Type = VisualType.Player,
                        VNum = bz.ItemInstance.ItemVNum,
                        Amount = purchase.Amount,
                        Price = purchase.Price,
                        Slot = newInv[0].Slot,
                        Upgrade = bz.ItemInstance.Upgrade,
                        Rarity = (byte)bz.ItemInstance.Rare
                    });
                    await TellTheSellerAsync(bz, purchase.Amount);
                    return;

                case TradeState.NotApplied:
                    if (BazaarHubOperations.CanApply(session))
                    {
                        await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NotEnoughSpace));
                    }

                    return;

                default:
                    // Someone else took it first, most likely from another channel.
                    logger.LogInformation(logLanguage[LogLanguageKey.BAZAAR_BUY_ERROR]);
                    await SendOfferUpdatedAsync(session);
                    await bazaarList.SearchAsync(session, new CBListPacket { Index = 0, ItemVNumFilter = new List<short>() });
                    return;
            }
        }

        public async Task ClaimAsync(ClientSession session, CScalcPacket claimPacket)
        {
            var bz = (await bazaarHub.GetBazaar(claimPacket.BazaarId, null, null, null, null, null, null, null, null)).FirstOrDefault();
            if ((bz?.BazaarItem == null) || (bz.ItemInstance == null) ||
                (bz.BazaarItem.SellerId != session.Character.CharacterId))
            {
                await session.SendPacketAsync(new RCScalcPacket
                { Type = VisualType.Player, Price = 0, RemainingAmount = 0, Amount = 0, Taxes = 0, Total = 0 });
                return;
            }

            // Sales can still land until the claim, so the checks assume the best case for gold
            // and the worst case for space.
            if ((bz.ItemInstance.Amount > 0) &&
                !inventoryService.CanAddItem(session.Character, bz.ItemInstance.ItemVNum))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NotEnoughSpace));
                await SendClaimFailureAsync(session, bz.BazaarItem, bz.ItemInstance.ItemVNum);
                return;
            }

            var maxGold = configuration.Value.MaxGoldAmount;
            if (session.Character.Gold + Payout(bz.BazaarItem, bz.BazaarItem.Amount) > maxGold)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.MaxGoldReached));
                await SendClaimFailureAsync(session, bz.BazaarItem, bz.ItemInstance.ItemVNum);
                return;
            }

            List<PlacedStack>? placed = null;
            var (state, claim) = await TradeAsync(session, LogLanguageKey.BAZAAR_DELETE_ERROR,
                operationId => bazaarHub.ClaimBazaarAsync(operationId, claimPacket.BazaarId, session.Character.CharacterId),
                answer => answer != null,
                async answer =>
                {
                    if (answer is null || !BazaarHubOperations.CanApply(session) || (session.Character.Gold + answer.Gold > maxGold))
                    {
                        return null;
                    }

                    IItemInstance? item = null;

                    if (answer.Item != null)
                    {
                        // Read back from the database: the claim crossed the bus as the base item type.
                        var listedId = answer.Item.Id;
                        var listed = await itemInstanceDao.FirstOrDefaultAsync(s => s.Id == listedId);
                        item = itemProvider.Convert(listed ?? answer.Item);
                        item.Id = Guid.NewGuid();
                        item.Amount = answer.ReturnedAmount;
                        if (!await BazaarHubOperations.CarryOptionsAsync(shellOptionService, itemInstanceDao, item, listedId))
                        {
                            return null;
                        }

                        placed = inventoryService.PlaceItem(session.Character,
                            InventoryItemInstance.Create(item, session.Character.CharacterId));
                        if (placed is not { Count: > 0 })
                        {
                            await BazaarHubOperations.DropAsync(itemInstanceDao, item);
                            return null;
                        }
                    }

                    session.Character.Gold += answer.Gold;
                    return async () =>
                    {
                        session.Character.Gold -= answer.Gold;
                        if (placed != null && item != null)
                        {
                            await TakeBackAsync(session, placed, item);
                        }
                    };
                });

            if (state != TradeState.Settled || claim == null)
            {
                if (state != TradeState.NotApplied || BazaarHubOperations.CanApply(session))
                {
                    await SendClaimFailureAsync(session, bz.BazaarItem, bz.ItemInstance.ItemVNum);
                }

                return;
            }

            // A sold-out listing hands back gold only; its row keeps the listed instance to tie it to the listing.
            var claimed = placed is { Count: > 0 }
                ? PlayerAction.OfPlaced(PlayerActionType.BazaarClaimed, placed, gold: claim.Gold)
                : [new PlayerAction(PlayerActionType.BazaarClaimed)
                {
                    ItemVNum = bz.ItemInstance.ItemVNum,
                    ItemInstanceId = bz.ItemInstance.Id,
                    Amount = claim.ReturnedAmount,
                    Gold = claim.Gold
                }];
            foreach (var action in claimed)
            {
                playerActionLog.Record(session.Character, action);
            }

            var newInv = placed?.Select(p => p.Stack).ToList();
            var listing = claim.Listing;
            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.PurchaseCompleted,
                2, bz.ItemInstance.ItemVNum.ToString(), claim.ReturnedAmount));
            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.PurchaseCompletedWithGoldUsed,
                4, claim.Gold));
            await session.SendPacketAsync(session.Character.GenerateGold());
            if (newInv != null)
            {
                await session.SendPacketAsync(newInv.GeneratePocketChange());
            }

            await session.SendPacketAsync(new RCScalcPacket
            {
                Type = VisualType.Player,
                Price = listing.Price,
                RemainingAmount = claim.SoldAmount,
                Amount = listing.Amount,
                Taxes = (short)claim.Taxes,
                Total = claim.Gold + claim.Taxes,
                ItemVNum = bz.ItemInstance.ItemVNum
            });
            await bazaarList.SendOwnListingsAsync(session, new CSListPacket { Index = 0, Filter = BazaarStatusType.Default });
        }

        // Runs right after the placement, under the same packet lock, so nothing can have used it since.
        private async Task TakeBackAsync(ClientSession session, IReadOnlyCollection<PlacedStack> placed, IItemInstance item)
        {
            if (session.Character.Inventory.TryUndoPlacement(placed))
            {
                await BazaarHubOperations.DropAsync(itemInstanceDao, item);
            }
        }

        private long Payout(BazaarItemDto listing, short soldAmount)
        {
            var gross = listing.Price * soldAmount;
            return gross - bazaarFeeService.GetSaleTax(gross, listing.MedalUsed);
        }

        private static Task SendOfferUpdatedAsync(ClientSession session) =>
            session.SendPacketAsync(I18NPackets.Modali(1, Game18NConstString.OfferUpdated));

        private static Task SendClaimFailureAsync(ClientSession session, BazaarItemDto listing, short itemVNum) =>
            session.SendPacketAsync(new RCScalcPacket
            {
                Type = VisualType.Player, Price = listing.Price, RemainingAmount = 0,
                Amount = listing.Amount, Taxes = 0, Total = 0, ItemVNum = itemVNum
            });

        private Task TellTheSellerAsync(BazaarLink listing, short amount)
        {
            if (listing.BazaarItem is not { } sold || listing.ItemInstance is not { } item)
            {
                return Task.CompletedTask;
            }

            var line = new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = sold.SellerId,
                Type = SayColorType.Green,
                Message = Game18NConstString.SoldItemBazar,
                ArgumentType = 2,
                Game18NArguments = { item.ItemVNum.ToString(), amount }
            };
            return pubSubHub.SendMessageAsync(new PostedPacket
            {
                Packet = packetSerializer.Serialize(new[] { line }),
                ReceiverType = ReceiverType.OnlySomeone,
                ReceiverCharacter = new Character { Id = sold.SellerId, Name = listing.SellerName }
            });
        }

        public async Task ChangePriceAsync(ClientSession session, CModPacket packet)
        {
            var bzs = await bazaarHub.GetBazaar(packet.BazaarId, null, null, null, null, null, null, null, null);
            var bz = bzs.FirstOrDefault();
            if ((bz == null) || (bz.BazaarItem?.SellerId != session.Character.CharacterId) ||
                (bz.BazaarItem?.Price == packet.NewPrice))
            {
                logger.LogError(logLanguage[LogLanguageKey.BAZAAR_MOD_ERROR]);
                return;
            }

            if (bz.BazaarItem?.Amount != bz.ItemInstance?.Amount)
            {
                await session.SendPacketAsync(I18NPackets.Modali(1, Game18NConstString.CannotChangePriceSoldItems));
                return;
            }

            if (packet.NewPrice < 0 || packet.Amount <= 0 || packet.NewPrice > long.MaxValue / packet.Amount)
            {
                return;
            }

            var maxPrice = session.Character.BazaarMedal == null
                ? bazaarFeeService.GetMaxPriceWithoutMedal()
                : configuration.Value.MaxGoldAmount;
            if (packet.NewPrice * packet.Amount > maxPrice)
            {
                await session.SendPacketAsync(I18NPackets.Modali(1, Game18NConstString.NotExceedMaxPrice, 4, maxPrice));
                return;
            }

            if (bz.BazaarItem?.Amount == packet.Amount)
            {
                BazaarLink? bzMod;
                try
                {
                    var operationId = Guid.NewGuid();
                    bzMod = await BazaarHubOperations.RequestAsync(() => bazaarHub.ModifyBazaarAsync(
                        operationId, packet.BazaarId, session.Character.CharacterId, packet.NewPrice));
                }
                catch (MasterUnreachableException e)
                {
                    logger.LogError(e, logLanguage[LogLanguageKey.BAZAAR_MOD_ERROR]);
                    bzMod = null;
                }

                if ((bzMod != null) && (bzMod.BazaarItem?.Price == packet.NewPrice))
                {
                    await bazaarList.SendOwnListingsAsync(session, new CSListPacket { Index = 0, Filter = BazaarStatusType.Default });
                    await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.NewSellingPrice,
                        4, bzMod.BazaarItem?.Price ?? 0));
                    return;
                }
            }

            await session.SendPacketAsync(I18NPackets.Modali(1, Game18NConstString.OfferUpdated));
        }
    }
}
