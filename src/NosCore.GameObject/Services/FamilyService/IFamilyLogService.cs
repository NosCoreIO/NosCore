//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Family;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.FamilyService
{
    public interface IFamilyLogService
    {
        /// <summary>Each argument fills the next of the entry's four argument columns, in order.</summary>
        Task AddAsync(long familyId, FamilyLogType type, params object[] arguments);

        Task AddLevelUpsAsync(long familyId, string characterName, byte previousLevel, byte level);

        Task AddChampionLevelUpsAsync(long familyId, string characterName, byte previousLevel, byte level);

        /// <summary>The newest entries first, without the warehouse's own entries.</summary>
        Task<IReadOnlyList<FamilyLogDto>> GetHistoryAsync(long familyId);

        /// <summary>The warehouse's own entries, newest first.</summary>
        Task<IReadOnlyList<FamilyLogDto>> GetWarehouseHistoryAsync(long familyId);

        Task<IReadOnlyList<FamilyLogDto>> GetWarehouseRemovalsSinceAsync(long familyId, Instant since);

        Task<bool> HasWrittenDailyMessageTodayAsync(long familyId, string characterName);

        /// <summary>The entries the family's daily limits count follow a member to their new name.</summary>
        Task FollowRenameAsync(long familyId, string previousName, string name);
    }
}
