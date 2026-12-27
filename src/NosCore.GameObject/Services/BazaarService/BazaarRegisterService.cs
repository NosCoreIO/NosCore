//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using Microsoft.Extensions.Options;
using NosCore.Algorithm.BazaarFeeService;
using NosCore.Core.Configuration;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Bazaar;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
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
            IOptions<WorldConfiguration> configuration,
            IBazaarFeeService bazaarFeeService, IBazaarListService bazaarList,
            IMinilandService minilandService, IPlayerActionLogService playerActionLog, IClock clock)
        : IBazaarRegisterService
    {
        public async Task ListAsync(ClientSession session, CRegPacket listing)
        {
            var medal = session.Character.BazaarMedal;
            if (listing.Amount <= 0 || listing.Price < 0 || listing.Price > long.MaxValue / listing.Amount
                || listing.Durability.Days() is not { } days)
            {
                return;
            }

            // The window offers what a medal gives for as long as it stays open, also once the medal has run out.
            if (medal == null && (listing.MedalUsed != 0 || listing.Durability > BazaarListingDuration.OneDay))
            {
                await session.SendPacketAsync(I18NPackets.Modali(1, Game18NConstString.NosMerchantExpired));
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
                await session.SendPacketAsync(I18NPackets.Modali(1, Game18NConstString.NoItemsToListThem));
                return;
            }

            if (!bazar.ItemInstance.IsSoldable() || bazar.ItemInstance.IsBound() || bazar.ItemInstance.IsActivated()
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

        // The client blanks its own listings until they are sent again, so a refused change needs them as well.
        public async Task ChangePriceAsync(ClientSession session, CModPacket packet)
        {
            var refusal = await TryChangePriceAsync(session, packet);
            await bazaarList.SendOwnListingsAsync(session, new CSListPacket { Index = 0, Filter = BazaarStatusType.Default });
            await session.SendPacketAsync(refusal ?? (IPacket)session.Character.GenerateSayi(SayColorType.Yellow,
                Game18NConstString.NewSellingPrice, 4, packet.NewPrice));
        }

        private async Task<ModaliPacket?> TryChangePriceAsync(ClientSession session, CModPacket packet)
        {
            var offerUpdated = I18NPackets.Modali(1, Game18NConstString.OfferUpdated);
            var bz = (await bazaarHub.GetBazaar(packet.BazaarId, null, null, null, null, null, null, null, null)).FirstOrDefault();
            if (bz?.BazaarItem is not { } listing || bz.ItemInstance is not { } item || listing.SellerId != session.Character.CharacterId)
            {
                return offerUpdated;
            }

            if (listing.Amount != item.Amount)
            {
                return I18NPackets.Modali(1, Game18NConstString.CannotChangePriceSoldItems);
            }

            if (packet.NewPrice < 0 || packet.Amount != listing.Amount || packet.NewPrice > long.MaxValue / packet.Amount)
            {
                return offerUpdated;
            }

            if (RefusePrice(packet.NewPrice, packet.Amount, session.Character.BazaarMedal != null) is { } refusal)
            {
                return refusal;
            }

            var changed = await listings.ChangePriceAsync(packet.BazaarId, session.Character.CharacterId, packet.NewPrice);
            await bazaarList.RefreshAsync(packet.BazaarId);
            return changed ? null : offerUpdated;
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
