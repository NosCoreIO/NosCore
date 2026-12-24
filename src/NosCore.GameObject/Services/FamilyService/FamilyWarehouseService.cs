//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Miniland;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.WarehouseService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.ServerPackets.Warehouse;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using FamilyAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;
using FamilyLogType = NosCore.Data.Enumerations.Family.FamilyLogType;

namespace NosCore.GameObject.Services.FamilyService
{
    public class FamilyWarehouseService(IWarehouseTransferService transfer, IFamilyLogService familyLogService, IClock clock,
            IMinilandService minilandService)
        : IFamilyWarehouseService
    {
        private const int DailyRemovalsPerMember = 100;
        private const int DailyRemovalsPerFamily = 200;
        private static readonly LocalTime DailyReset = new(5, 0);

        public async Task OpenAsync(ClientSession session)
        {
            if (session.Character.CastLine != null)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CannotWarehouseWhileFishing));
                return;
            }

            var family = session.Character.Family;
            if (family == null || family.WarehouseSize == 0 || !CanPut(session, family))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NotQualifiedForWarehouse));
                return;
            }

            var items = await transfer.OpenItemsAsync(session, family.FamilyId, WarehouseType.FamilyWareHouse);
            session.Character.OpenWarehouse(WarehouseType.FamilyWareHouse);
            await session.SendPacketAsync(new FStashAllPacket
            {
                WarehouseSize = family.WarehouseSize,
                Items = items.Select(s => s.Item.GenerateWarehouseSubPacket(s.Slot)).ToList()
            });
        }

        public Task<IItemInstance?> GetItemAsync(ClientSession session, short warehouseSlot)
        {
            var family = session.Character.Family;
            return family == null || family.WarehouseSize == 0 || !CanPut(session, family)
                ? Task.FromResult<IItemInstance?>(null)
                : transfer.GetItemAsync(family.FamilyId, WarehouseType.FamilyWareHouse, warehouseSlot);
        }

        public async Task OpenHistoryAsync(ClientSession session)
        {
            var family = session.Character.Family;
            if (family == null || !family.CanGetHistory(session.Character.CharacterId))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NotAuthorized));
                return;
            }

            await session.SendPacketAsync(GenerateFslog(await familyLogService.GetWarehouseHistoryAsync(family.FamilyId), clock.GetCurrentInstant()));
        }

        public async Task DepositAsync(ClientSession session, PocketType pocket, short slot, short amount, short warehouseSlot)
        {
            if (!CanUse(session))
            {
                return;
            }

            var family = session.Character.Family;
            if (family == null || !CanPut(session, family))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NotQualifiedForWarehouse));
                return;
            }

            var source = session.Character.Inventory.LoadBySlotAndType(slot, (NoscorePocketType)pocket);
            var installed = source != null && minilandService.IsInstalled(session.Character.CharacterId, source);
            var refusal = source?.ItemInstance switch
            {
                { Item.ItemType: ItemType.Quest1 or ItemType.Quest2 } => Game18NConstString.CannotStoreInWarehouse,
                { } item when !item.CanChangeHands() => Game18NConstString.CannotPutInWarehouse,
                { } when installed => Game18NConstString.CannotPutInWarehouse,
                _ => (Game18NConstString?)null
            };
            if (refusal is { } message)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, message));
                return;
            }

            if (await transfer.DepositAsync(session, Slots(family), pocket, slot, amount, warehouseSlot) is { } deposit)
            {
                await familyLogService.AddAsync(family.FamilyId, FamilyLogType.WareHouseAdded, session.Character.Name,
                    deposit.Stored.ItemVNum, deposit.Amount);
            }
        }

        public async Task WithdrawAsync(ClientSession session, short warehouseSlot, short amount)
        {
            if (!CanUse(session))
            {
                return;
            }

            var family = session.Character.Family;
            if (family == null || !CanTake(session, family))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NotQualifiedForWarehouse));
                return;
            }

            if (await DailyLimitReachedAsync(session, family) is { } limit)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(limit));
                return;
            }

            var taken = await transfer.WithdrawAsync(session, Slots(family), warehouseSlot, amount);
            if (taken != null)
            {
                await familyLogService.AddAsync(family.FamilyId, FamilyLogType.WareHouseRemoved, session.Character.Name, taken.ItemVNum, amount);
            }
        }

        public async Task MoveAsync(ClientSession session, short sourceSlot, short amount, short destinationSlot)
        {
            if (!CanUse(session))
            {
                return;
            }

            var family = session.Character.Family;
            if (family == null || !CanTake(session, family))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NotQualifiedForWarehouse));
                return;
            }

            await transfer.MoveAsync(session, Slots(family), sourceSlot, amount, destinationSlot);
        }

        private async Task<Game18NConstString?> DailyLimitReachedAsync(ClientSession session, Family family)
        {
            if (family.AuthorityOf(session.Character.CharacterId) == FamilyAuthority.Head)
            {
                return null;
            }

            var removals = await familyLogService.GetWarehouseRemovalsSinceAsync(family.FamilyId, LastDailyReset());
            if (removals.Count >= DailyRemovalsPerFamily)
            {
                return Game18NConstString.FamilyWarehouseUsageDailyLimitReachedPerFamily;
            }

            return removals.Count(s => s.FirstArgument == session.Character.Name) >= DailyRemovalsPerMember
                ? Game18NConstString.FamilyWarehouseUsageDailyLimitReachedPerPlayer
                : null;
        }

        private Instant LastDailyReset()
        {
            var zone = DateTimeZoneProviders.Tzdb.GetSystemDefault();
            var local = clock.GetCurrentInstant().InZone(zone).LocalDateTime;
            var day = local.TimeOfDay >= DailyReset ? local.Date : local.Date.PlusDays(-1);
            return zone.AtLeniently(day + DailyReset).ToInstant();
        }

        // As with the personal warehouse, nothing moves while a trade or the player's own shop could be holding it.
        private static bool CanUse(ClientSession session) =>
            session.Character.IsWarehouseOpen(WarehouseType.FamilyWareHouse) && !session.Character.InExchangeOrShop;

        private static WarehouseSlots Slots(Family family) =>
            new(family.FamilyId, WarehouseType.FamilyWareHouse, family.WarehouseSize);

        private static bool CanPut(ClientSession session, Family family) => family.AuthorityOf(session.Character.CharacterId) switch
        {
            FamilyAuthority.Head or FamilyAuthority.Assistant => true,
            FamilyAuthority.Manager => family.ManagerAuthorityType != FamilyAuthorityType.NONE,
            _ => family.MemberAuthorityType != FamilyAuthorityType.NONE
        };

        private static bool CanTake(ClientSession session, Family family) => family.AuthorityOf(session.Character.CharacterId) switch
        {
            FamilyAuthority.Head or FamilyAuthority.Assistant => true,
            FamilyAuthority.Manager => family.ManagerAuthorityType == FamilyAuthorityType.ALL,
            _ => family.MemberAuthorityType == FamilyAuthorityType.ALL
        };

        private static FslogStcPacket GenerateFslog(IEnumerable<FamilyLogDto> history, Instant now) => new()
        {
            Entries = history.Select(s => (FslogStcSubPacket?)new FslogStcSubPacket
            {
                Type = s.FamilyLogType == FamilyLogType.WareHouseAdded ? FamilyWarehouseLogType.Deposit : FamilyWarehouseLogType.Withdrawal,
                CharacterName = s.FirstArgument,
                ItemVNum = ParseShort(s.SecondArgument),
                Amount = ParseShort(s.ThirdArgument),
                HoursAgo = (int)(now - s.Timestamp).TotalHours
            }).ToList()
        };

        private static short ParseShort(string? value) =>
            short.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : default;
    }
}
