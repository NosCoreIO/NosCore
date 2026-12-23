//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using System;
using NodaTime;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Auction;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static NosCore.Packets.ServerPackets.Auction.RcbListPacket;

namespace NosCore.GameObject.Services.BazaarService
{
    public interface IBazaarListService
    {
        Task SearchAsync(ClientSession session, CBListPacket packet);

        Task SendOwnListingsAsync(ClientSession session, CSListPacket packet);

        // Has the master show a listing this channel changed, or found changed.
        Task RefreshAsync(long bazaarItemId);
    }

    public class BazaarListService(IBazaarHub bazaarHttpClient, IClock clock, IBazaarListingInfoService listingInfoService,
            ILogger<BazaarListService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        : IBazaarListService
    {
        // The client shows three pages of ten rows per request and drops anything past that.
        private const int PageSize = 30;

        public async Task SearchAsync(ClientSession session, CBListPacket packet)
        {
            var definitivelist = await bazaarHttpClient.SearchBazaarAsync(new BazaarSearch
            {
                TypeFilter = packet.TypeFilter,
                SubTypeFilter = packet.SubTypeFilter,
                LevelFilter = packet.LevelFilter,
                RareFilter = packet.RareFilter,
                UpgradeFilter = packet.UpgradeFilter,
                OrderFilter = packet.OrderFilter,
                ItemVNumFilter = packet.ItemVNumFilter?.ToList() ?? new List<short>(),
                Language = session.Account.Language,
                Index = packet.Index,
                PageSize = PageSize
            });
            var now = clock.GetCurrentInstant();
            var infos = await listingInfoService.GenerateInfosAsync(definitivelist);

            await session.SendPacketAsync(new RcbListPacket
            {
                PageIndex = packet.Index,
                Items = definitivelist
                    .Select(bzlink => new RcbListElementPacket
                    {
                        AuctionId = bzlink.BazaarItem.BazaarItemId,
                        OwnerId = bzlink.BazaarItem.SellerId,
                        OwnerName = bzlink.SellerName,
                        ItemId = bzlink.ItemInstance.ItemVNum,
                        Amount = bzlink.ItemInstance.Amount,
                        IsPackage = bzlink.BazaarItem.IsPackage,
                        Price = bzlink.BazaarItem.Price,
                        MinutesLeft = (long)(bzlink.BazaarItem.ExpiresAt() - now).TotalMinutes,
                        Unknown1 = 2,
                        Unknown = 0,
                        Rarity = bzlink.ItemInstance.Rare,
                        Upgrade = bzlink.ItemInstance.Upgrade,
                        EInfo = infos.GetValueOrDefault(bzlink.ItemInstance.Id)
                    }).ToList() as List<RcbListElementPacket?>
            });
        }

        public async Task SendOwnListingsAsync(ClientSession session, CSListPacket packet)
        {
            var owned = await bazaarHttpClient.GetBazaar(-1, null, null, null, null, null, null, null,
                session.Character.CharacterId);
            var now = clock.GetCurrentInstant();
            var page = owned
                .Select(link => (Link: link, Status: StatusOf(link, now)))
                .Where(s => packet.Filter == BazaarStatusType.Default || packet.Filter == s.Status)
                .OrderBy(s => s.Link.BazaarItem.BazaarItemId)
                .Skip(packet.Index * PageSize)
                .Take(PageSize)
                .ToList();
            var infos = await listingInfoService.GenerateInfosAsync(page.Select(s => s.Link).ToList());

            await session.SendPacketAsync(new RcsListPacket
            {
                PageNumber = packet.Index,
                Filter = packet.Filter,
                Items = page.Select(s => new RcsListPacket.RcsListElementPacket
                {
                    AuctionId = s.Link.BazaarItem.BazaarItemId,
                    OwnerId = s.Link.BazaarItem.SellerId,
                    ItemId = s.Link.ItemInstance.ItemVNum,
                    SoldAmount = s.Link.BazaarItem.Amount - s.Link.ItemInstance.Amount,
                    Amount = s.Link.BazaarItem.Amount,
                    IsPackage = s.Link.BazaarItem.IsPackage,
                    Status = s.Status,
                    Price = s.Link.BazaarItem.Price,
                    MinutesLeft = MinutesUntil(s.Status == BazaarStatusType.DelayExpired
                        ? s.Link.BazaarItem.DeletedAt() : s.Link.BazaarItem.ExpiresAt(), now),
                    IsSellerUsingMedal = s.Link.BazaarItem.MedalUsed,
                    Unknown = 0,
                    Rarity = s.Link.ItemInstance.Rare,
                    Upgrade = s.Link.ItemInstance.Upgrade,
                    EInfo = infos.GetValueOrDefault(s.Link.ItemInstance.Id)
                }).ToList<RcsListPacket.RcsListElementPacket?>()
            });
        }

        public async Task RefreshAsync(long bazaarItemId)
        {
            try
            {
                await bazaarHttpClient.RefreshBazaarAsync(bazaarItemId);
            }
            catch (Exception e)
            {
                logger.LogWarning(e, logLanguage[LogLanguageKey.BAZAAR_LISTING_NOT_REFRESHED], bazaarItemId);
            }
        }

        private static BazaarStatusType StatusOf(BazaarLink link, Instant now) =>
            MinutesUntil(link.BazaarItem.ExpiresAt(), now) < 0 ? BazaarStatusType.DelayExpired
            : link.ItemInstance.Amount > 0 ? BazaarStatusType.OnSale
            : BazaarStatusType.Solded;

        private static long MinutesUntil(Instant instant, Instant now) => (long)(instant - now).TotalMinutes;
    }
}
