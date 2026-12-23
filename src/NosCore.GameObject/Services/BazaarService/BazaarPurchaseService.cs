//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.InterChannelCommunication;
using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Bazaar;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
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

    public class BazaarPurchaseService(IBagTransferService bag, IBazaarHub bazaarHub,
            IBazaarListingService listings, ILogger<BazaarPurchaseService> logger,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, IPubSubHub pubSubHub, ISerializer packetSerializer,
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
            if (session.Character.Gold < price)
            {
                await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.InsufficientGoldAvailable));
                await session.SendPacketAsync(I18NPackets.Modali(1, Game18NConstString.InsufficientGoldAvailable));
                return;
            }

            var characterId = session.Character.CharacterId;
            var (state, placed) = await bag.PutInAsync(session, async () =>
                await listings.SellAsync(purchase.BazaarId, characterId, purchase.Amount, purchase.Price) is { } bought
                    ? new BagArrival(bought, -price)
                    : null);
            if (state != BagTransferState.NoRoom)
            {
                await bazaarList.RefreshAsync(purchase.BazaarId);
            }

            switch (state)
            {
                case BagTransferState.Stored:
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

                case BagTransferState.NoRoom:
                    await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NotEnoughSpace));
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

        private async Task TellTheSellerAsync(BazaarLink listing, short amount)
        {
            if (listing.BazaarItem is not { } sold || listing.ItemInstance is not { } item)
            {
                return;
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
            try
            {
                await pubSubHub.SendMessageAsync(new PostedPacket
                {
                    Packet = packetSerializer.Serialize(new[] { line }),
                    ReceiverType = ReceiverType.OnlySomeone,
                    ReceiverCharacter = new Character { Id = sold.SellerId, Name = listing.SellerName }
                });
            }
            catch (MasterUnavailableException e)
            {
                logger.LogWarning(e, logLanguage[LogLanguageKey.BAZAAR_SELLER_NOT_TOLD], sold.BazaarItemId);
            }
        }
    }
}
