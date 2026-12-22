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
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Bazaar;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Audit;
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.GameObject.Services.BazaarService
{
    public interface IBazaarRegisterService
    {
        Task ListAsync(ClientSession session, CRegPacket listing);

        Task ChangePriceAsync(ClientSession session, CModPacket change);
    }

    // A seller putting an item up for sale, and changing the price of a listing nothing was sold from yet.
    public class BazaarRegisterService(IBazaarTradeService trade, IBazaarHub bazaarHub, IOptions<WorldConfiguration> configuration,
            IDao<IItemInstanceDto?, Guid> itemInstanceDao, ILogger<BazaarRegisterService> logger,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, IShellOptionService shellOptionService, IBazaarFeeService bazaarFeeService,
            IBazaarListService bazaarList, IMinilandService minilandService, IPlayerActionLogService playerActionLog,
            IItemDeliveryService itemDelivery)
        : IBazaarRegisterService
    {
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
            var (state, result) = await trade.TradeAsync(session, LogLanguageKey.BAZAAR_ADD_ERROR,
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
                case BazaarTradeState.Unreachable:
                    _ = await itemInstanceDao.TryDeleteAsync(listed.Id);
                    break;

                case BazaarTradeState.Refused when result == LanguageKey.LIMIT_EXCEEDED:
                    _ = await itemInstanceDao.TryDeleteAsync(listed.Id);
                    await session.SendPacketAsync(I18NPackets.Modali(1, Game18NConstString.ListedMaxItemsNumber));
                    break;

                case BazaarTradeState.Settled:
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
