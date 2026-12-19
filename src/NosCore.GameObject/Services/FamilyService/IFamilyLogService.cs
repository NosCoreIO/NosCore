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

        /// <summary>The newest entries first, without the warehouse's own entries.</summary>
        IReadOnlyList<FamilyLogDto> GetHistory(long familyId);

        /// <summary>The warehouse's own entries, newest first.</summary>
        IReadOnlyList<FamilyLogDto> GetWarehouseHistory(long familyId);

        IReadOnlyList<FamilyLogDto> GetWarehouseRemovalsSince(long familyId, Instant since);

        Task<bool> HasWrittenDailyMessageTodayAsync(long familyId, string characterName);
    }
}
