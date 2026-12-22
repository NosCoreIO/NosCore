//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ShellOptionService;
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
    public interface IBazaarPurchaseService
    {
        Task BuyAsync(ClientSession session, CBuyPacket purchase);
    }

    public class BazaarPurchaseService(IBazaarTradeService trade, IInventoryService inventoryService, IBazaarHub bazaarHub,
            IDao<IItemInstanceDto?, Guid> itemInstanceDao, ILogger<BazaarPurchaseService> logger,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, IShellOptionService shellOptionService,
            IItemGenerationService itemProvider, IPubSubHub pubSubHub, ISerializer packetSerializer,
            IBazaarListService bazaarList, IPlayerActionLogService playerActionLog)
        : IBazaarPurchaseService
    {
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
            var (state, _) = await trade.TradeAsync(session, LogLanguageKey.BAZAAR_BUY_ERROR,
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
                        await trade.TakeBackAsync(session, placed, item);
                    };
                });

            switch (state)
            {
                case BazaarTradeState.Settled when placed is { Count: > 0 }:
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

                case BazaarTradeState.NotApplied:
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

        private static Task SendOfferUpdatedAsync(ClientSession session) =>
            session.SendPacketAsync(I18NPackets.Modali(1, Game18NConstString.OfferUpdated));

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
    }
}
