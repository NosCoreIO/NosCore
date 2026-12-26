//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.Family;
using NosCore.GameObject.InterChannelCommunication;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.FamilyService
{
    public interface IFamilyProgressionService
    {
        /// <returns>null when the character is not in that family.</returns>
        Task<FamilyExperienceGain?> AddExperienceAsync(long familyId, long characterId, string characterName, int experience,
            Occurrence earned);

        /// <returns>null when the family does not exist.</returns>
        Task<FamilyExperienceGain?> AdvanceQuestsAsync(long familyId, long? characterId, FamilyQuestObjective objective, int amount,
            int? parameter, Occurrence earned);

        // One report for a whole team, stored in one go.
        /// <returns>null when the family does not exist.</returns>
        Task<FamilyExperienceGain?> AdvanceMembersQuestsAsync(long familyId, IReadOnlyList<long> characterIds,
            FamilyQuestObjective objective, int? parameter, Occurrence earned);

        // Once a month: the families that came first last month complete their ranking mission.
        Task CloseRankingMonthIfDueAsync(Instant now);
    }
}
