//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Networking;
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
    }

    public class BazaarListService(IBazaarHub bazaarHttpClient, IClock clock, IBazaarListingInfoService listingInfoService)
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
            var list = new List<RcsListPacket.RcsListElementPacket?>();
            var bzlist = await bazaarHttpClient.GetBazaar(-1, packet.Index, 50, 0, 0, 0, 0, 0,
                session.Character.CharacterId);
            var infos = await listingInfoService.GenerateInfosAsync(bzlist);

            foreach (var bz in bzlist)
            {
                var soldedAmount = bz.BazaarItem.Amount - bz.ItemInstance.Amount;
                int amount = bz.BazaarItem.Amount;
                var isNosbazar = bz.BazaarItem.MedalUsed;
                var price = bz.BazaarItem.Price;
                var minutesLeft = (long)(bz.BazaarItem.ExpiresAt() - clock.GetCurrentInstant()).TotalMinutes;
                var status = minutesLeft >= 0 ? soldedAmount < amount ? BazaarStatusType.OnSale
                    : BazaarStatusType.Solded : BazaarStatusType.DelayExpired;
                if (status == BazaarStatusType.DelayExpired)
                {
                    minutesLeft = (long)(bz.BazaarItem.DeletedAt() - clock.GetCurrentInstant()).TotalMinutes;
                }

                if ((packet.Filter == BazaarStatusType.Default) || (packet.Filter == status))
                {
                    list.Add(new RcsListPacket.RcsListElementPacket
                    {
                        AuctionId = bz.BazaarItem.BazaarItemId,
                        OwnerId = bz.BazaarItem.SellerId,
                        ItemId = bz.ItemInstance.ItemVNum,
                        SoldAmount = soldedAmount,
                        Amount = amount,
                        IsPackage = bz.BazaarItem.IsPackage,
                        Status = status,
                        Price = price,
                        MinutesLeft = minutesLeft,
                        IsSellerUsingMedal = isNosbazar,
                        Unknown = 0,
                        Rarity = bz.ItemInstance.Rare,
                        Upgrade = bz.ItemInstance.Upgrade,
                        EInfo = infos.GetValueOrDefault(bz.ItemInstance.Id)
                    });
                }
            }

            await session.SendPacketAsync(new RcsListPacket
            {
                PageNumber = packet.Index,
                Filter = packet.Filter,
                Items = list
            });
        }
    }
}
