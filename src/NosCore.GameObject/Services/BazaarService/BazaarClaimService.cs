//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
using NosCore.Algorithm.BazaarFeeService;
using NosCore.Core.Configuration;
using NosCore.Data.Dto;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Bazaar;
using NosCore.Shared.Enumerations;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Audit;
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.GameObject.Services.BazaarService
{
    public interface IBazaarClaimService
    {
        Task ClaimAsync(ClientSession session, CScalcPacket claim);
    }

    // A seller collecting what a listing earned, and what is left of it once it sold out, expired or is withdrawn.
    public class BazaarClaimService(IBagTransferService bag, IInventoryService inventoryService, IOptions<WorldConfiguration> configuration,
            IBazaarHub bazaarHub, IBazaarListingService listings, IBazaarFeeService bazaarFeeService, IBazaarListService bazaarList,
            IPlayerActionLogService playerActionLog)
        : IBazaarClaimService
    {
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

            BazaarCollection? collected = null;
            var (state, placed) = await bag.PutInAsync(session, async () =>
            {
                collected = await listings.CollectAsync(claimPacket.BazaarId, session.Character.CharacterId);
                return collected != null && session.Character.Gold + collected.Gold <= maxGold
                    ? new BagArrival(collected.Unsold, collected.Gold)
                    : null;
            });
            await bazaarList.RefreshAsync(claimPacket.BazaarId);
            if (state != BagTransferState.Stored || collected == null)
            {
                await SendClaimFailureAsync(session, bz.BazaarItem, bz.ItemInstance.ItemVNum);
                return;
            }

            var returned = (short)(collected.Listing.Amount - collected.SoldAmount);
            // A sold-out listing hands back gold only; its row keeps the listed instance to tie it to the listing.
            var claimed = placed.Count > 0
                ? PlayerAction.OfPlaced(PlayerActionType.BazaarClaimed, placed, gold: collected.Gold)
                : [new PlayerAction(PlayerActionType.BazaarClaimed)
                {
                    ItemVNum = bz.ItemInstance.ItemVNum,
                    ItemInstanceId = bz.ItemInstance.Id,
                    Amount = returned,
                    Gold = collected.Gold
                }];
            foreach (var action in claimed)
            {
                playerActionLog.Record(session.Character, action);
            }

            var listing = collected.Listing;
            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.PurchaseCompleted,
                2, bz.ItemInstance.ItemVNum.ToString(), returned));
            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.PurchaseCompletedWithGoldUsed,
                4, collected.Gold));
            await session.SendPacketAsync(session.Character.GenerateGold());
            if (placed.Count > 0)
            {
                await session.SendPacketAsync(placed.Select(p => p.Stack).ToList().GeneratePocketChange());
            }

            await session.SendPacketAsync(new RCScalcPacket
            {
                Type = VisualType.Player,
                Price = listing.Price,
                RemainingAmount = collected.SoldAmount,
                Amount = listing.Amount,
                Taxes = (short)collected.Taxes,
                Total = collected.Gold + collected.Taxes,
                ItemVNum = bz.ItemInstance.ItemVNum
            });
            await bazaarList.SendOwnListingsAsync(session, new CSListPacket { Index = 0, Filter = BazaarStatusType.Default });
        }

        private long Payout(BazaarItemDto listing, short soldAmount)
        {
            var gross = listing.Price * soldAmount;
            return gross - bazaarFeeService.GetSaleTax(gross, listing.MedalUsed);
        }

        private static Task SendClaimFailureAsync(ClientSession session, BazaarItemDto listing, short itemVNum) =>
            session.SendPacketAsync(new RCScalcPacket
            {
                Type = VisualType.Player, Price = listing.Price, RemainingAmount = 0,
                Amount = listing.Amount, Taxes = 0, Total = 0, ItemVNum = itemVNum
            });
    }
}
