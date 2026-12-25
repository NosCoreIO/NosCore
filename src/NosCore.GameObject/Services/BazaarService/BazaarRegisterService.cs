//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NosCore.Algorithm.BazaarFeeService;
using NosCore.Core.Configuration;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Bazaar;
using NosCore.Packets.ServerPackets.UI;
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
    public class BazaarRegisterService(IBagTransferService bag, IBazaarHub bazaarHub, IBazaarListingService listings,
            IOptions<WorldConfiguration> configuration, ILogger<BazaarRegisterService> logger,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, IBazaarFeeService bazaarFeeService, IBazaarListService bazaarList,
            IMinilandService minilandService, IPlayerActionLogService playerActionLog, IClock clock)
        : IBazaarRegisterService
    {
        public async Task ListAsync(ClientSession session, CRegPacket listing)
        {
            var medal = session.Character.BazaarMedal;
            if (listing.Amount <= 0 || listing.Price < 0 || listing.Price > long.MaxValue / listing.Amount
                || listing.Durability.Days() is not { } days || (medal == null && listing.Durability > BazaarListingDuration.OneDay))
            {
                return;
            }

            var price = listing.Price * listing.Amount;
            var tax = bazaarFeeService.GetListingFee(price, days, medal != null);
            if (session.Character.Gold < tax)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NoGoldToPayFee));
                return;
            }

            var pocket = listing.Inventory == 4 ? NoscorePocketType.Equipment : (NoscorePocketType)listing.Inventory;
            var bazar = session.Character.Inventory.LoadBySlotAndType(listing.Slot, pocket);
            if ((bazar?.ItemInstance == null) || (listing.Amount > bazar.ItemInstance.Amount))
            {
                return;
            }

            if (!bazar.ItemInstance.Item.IsSoldable || bazar.ItemInstance.IsBound() || bazar.ItemInstance.IsActivated()
                || minilandService.IsInstalled(session.Character.CharacterId, bazar))
            {
                await session.SendPacketAsync(I18NPackets.Modali(1, Game18NConstString.CantListItem));
                return;
            }

            if (RefusePrice(listing.Price, listing.Amount, medal != null) is { } refusal)
            {
                await session.SendPacketAsync(refusal);
                return;
            }

            if (await listings.IsAtLimitAsync(session.Character.CharacterId, medal != null))
            {
                await session.SendPacketAsync(I18NPackets.Modali(1, Game18NConstString.ListedMaxItemsNumber));
                return;
            }

            var listed = (IItemInstance)bazar.ItemInstance.Clone();
            listed.Id = Guid.NewGuid();
            listed.Amount = listing.Amount;
            var stored = new BazaarItemDto
            {
                Amount = listing.Amount,
                DateStart = clock.GetCurrentInstant(),
                Duration = (short)(days * NodaConstants.HoursPerDay),
                IsPackage = listing.IsPackage,
                MedalUsed = medal != null,
                Price = listing.Price,
                SellerId = session.Character.CharacterId,
                ItemInstanceId = listed.Id
            };
            if (!await bag.TakeOutAsync(session, bazar, listing.Amount, () => listings.AddAsync(stored, listed, bazar.ItemInstanceId), tax))
            {
                return;
            }

            await bazaarList.RefreshAsync(stored.BazaarItemId);
            var left = session.Character.Inventory.ContainsKey(bazar.ItemInstanceId) ? bazar : null;
            playerActionLog.Record(session.Character, PlayerAction.OfItem(PlayerActionType.BazaarListed, bazar.ItemInstance, listing.Amount)
                with { Gold = price });
            await session.SendPacketAsync(left.GeneratePocketChange(
                listing.Inventory == 4 ? PocketType.Equipment : (PocketType)listing.Inventory, listing.Slot));
            await session.SendPacketAsync(session.Character.GenerateGold());
            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.ItemAddedToBazar));
            await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ItemAddedToBazar));
            await session.SendPacketAsync(new RCRegPacket { Type = VisualType.Player });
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

            if (RefusePrice(packet.NewPrice, packet.Amount, session.Character.BazaarMedal != null) is { } refusal)
            {
                await session.SendPacketAsync(refusal);
                return;
            }

            if (bz.BazaarItem?.Amount == packet.Amount)
            {
                var changed = await listings.ChangePriceAsync(packet.BazaarId, session.Character.CharacterId, packet.NewPrice);
                await bazaarList.RefreshAsync(packet.BazaarId);
                if (changed)
                {
                    await bazaarList.SendOwnListingsAsync(session, new CSListPacket { Index = 0, Filter = BazaarStatusType.Default });
                    await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.NewSellingPrice,
                        4, packet.NewPrice));
                    return;
                }
            }

            await session.SendPacketAsync(I18NPackets.Modali(1, Game18NConstString.OfferUpdated));
        }

        // A seller collects a whole sale at once, so a listing never asks for more than a character can carry.
        private ModaliPacket? RefusePrice(long price, short amount, bool hasMedal)
        {
            var maxTotal = Math.Min(bazaarFeeService.GetMaxTotalPrice(hasMedal), configuration.Value.MaxGoldAmount);
            if (price * amount > maxTotal)
            {
                return I18NPackets.Modali(1, Game18NConstString.NotExceedMaxPrice, 4, maxTotal);
            }

            var maxPerPiece = bazaarFeeService.GetMaxPricePerPiece(hasMedal);
            return price > maxPerPiece
                ? I18NPackets.Modali(1, Game18NConstString.UseMedalToEnterHigherPrice, 4, maxPerPiece)
                : null;
        }
    }
}
