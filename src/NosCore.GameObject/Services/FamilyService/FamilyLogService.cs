//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using Microsoft.EntityFrameworkCore;
using NodaTime;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Family;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Services.FamilyService
{
    public class FamilyLogService(IDao<FamilyLogDto, long> familyLogDao, IClock clock, IPubSubHub pubSubHub) : IFamilyLogService
    {
        private const int MaxArguments = 4;
        private const int ArgumentMaxLength = 255;
        private const int HistoryLength = 50;
        private const int WarehouseHistoryLength = 200;
        private const int ChampionLevelsPerLine = 10;

        public async Task AddAsync(long familyId, FamilyLogType type, params object[] arguments)
        {
            if (arguments.Length > MaxArguments)
            {
                throw new ArgumentOutOfRangeException(nameof(arguments), arguments.Length, null);
            }

            // A lost history line does not undo the action it records.
            _ = await MapExecutor.StepAwayAsync(() => familyLogDao.TryInsertOrUpdateAsync(new FamilyLogDto
            {
                FamilyId = familyId,
                FamilyLogType = type,
                FirstArgument = ArgumentAt(arguments, 0),
                SecondArgument = ArgumentAt(arguments, 1),
                ThirdArgument = ArgumentAt(arguments, 2),
                FourthArgument = ArgumentAt(arguments, 3),
                Timestamp = clock.GetCurrentInstant()
            }));
            await pubSubHub.AnnounceAsync(new FamilyHistoryChangedData { FamilyId = familyId });
        }

        public async Task<IReadOnlyList<FamilyLogDto>> GetHistoryAsync(long familyId) =>
            await MapExecutor.StepAwayAsync(() => Newest(familyLogDao.Where(s => s.FamilyId == familyId
                    && s.FamilyLogType != FamilyLogType.WareHouseAdded
                    && s.FamilyLogType != FamilyLogType.WareHouseRemoved), HistoryLength).ToListAsync());

        public async Task<IReadOnlyList<FamilyLogDto>> GetWarehouseHistoryAsync(long familyId) =>
            await MapExecutor.StepAwayAsync(() => Newest(familyLogDao.Where(s => s.FamilyId == familyId
                    && (s.FamilyLogType == FamilyLogType.WareHouseAdded || s.FamilyLogType == FamilyLogType.WareHouseRemoved)),
                WarehouseHistoryLength).ToListAsync());

        public async Task<IReadOnlyList<FamilyLogDto>> GetWarehouseRemovalsSinceAsync(long familyId, Instant since) =>
            await MapExecutor.StepAwayAsync(() => familyLogDao.Where(s => s.FamilyId == familyId
                && s.FamilyLogType == FamilyLogType.WareHouseRemoved
                && s.Timestamp >= since).ToListAsync());

        public async Task AddLevelUpsAsync(long familyId, string characterName, byte previousLevel, byte level)
        {
            for (var reached = previousLevel + 1; reached <= level; reached++)
            {
                if (IsAnnouncedLevel(reached))
                {
                    await AddAsync(familyId, FamilyLogType.LevelUp, characterName, reached);
                }
            }
        }

        public async Task AddChampionLevelUpsAsync(long familyId, string characterName, byte previousLevel, byte level)
        {
            for (var reached = previousLevel + 1; reached <= level; reached++)
            {
                if (reached % ChampionLevelsPerLine == 0)
                {
                    await AddAsync(familyId, FamilyLogType.ChampionLevelUp, characterName, reached);
                }
            }
        }

        public static bool IsAnnouncedLevel(int level) => level > 80 || (level > 20 && level % 10 == 0);

        public async Task<bool> HasWrittenDailyMessageTodayAsync(long familyId, string characterName)
        {
            var since = FamilyDay.StartOf(clock.GetCurrentInstant());
            return await MapExecutor.StepAwayAsync(() => familyLogDao.Where(s => s.FamilyId == familyId
                && s.FamilyLogType == FamilyLogType.DailyMessage
                && s.FirstArgument == characterName
                && s.Timestamp >= since).AnyAsync());
        }

        public async Task FollowRenameAsync(long familyId, string previousName, string name)
        {
            var since = FamilyDay.StartOf(clock.GetCurrentInstant());
            var counted = await familyLogDao.Where(s => s.FamilyId == familyId
                && (s.FamilyLogType == FamilyLogType.DailyMessage || s.FamilyLogType == FamilyLogType.WareHouseRemoved)
                && s.FirstArgument == previousName
                && s.Timestamp >= since).ToListAsync();
            foreach (var log in counted)
            {
                log.FirstArgument = name;
            }

            // The new name stands even if this fails.
            _ = await familyLogDao.TryInsertOrUpdateAsync(counted);
        }

        private static IQueryable<FamilyLogDto> Newest(IQueryable<FamilyLogDto> lines, int count) =>
            lines.OrderByDescending(s => s.Timestamp).ThenByDescending(s => s.FamilyLogId).Take(count);

        private static string? ArgumentAt(object[] arguments, int index)
        {
            if (index >= arguments.Length)
            {
                return null;
            }

            var value = Convert.ToString(arguments[index], CultureInfo.InvariantCulture) ?? string.Empty;
            return value.Length > ArgumentMaxLength ? value[..ArgumentMaxLength] : value;
        }
    }
}
