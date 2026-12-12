//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Family;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.FamilyService
{
    public interface IFamilyProgressionService
    {
        /// <returns>null when the character is not in that family.</returns>
        Task<FamilyExperienceGain?> AddExperienceAsync(long familyId, long characterId, string characterName, int experience);

        /// <returns>null when the family does not exist.</returns>
        Task<FamilyExperienceGain?> AdvanceQuestsAsync(long familyId, long? characterId, FamilyQuestObjective objective, int amount,
            int? parameter);

        // One request for a whole team, so a world that stops waiting part-way cannot leave the
        // remaining members uncounted.
        /// <returns>null when the family does not exist.</returns>
        Task<FamilyExperienceGain?> AdvanceMembersQuestsAsync(long familyId, IReadOnlyList<long> characterIds,
            FamilyQuestObjective objective, int? parameter);
    }
}
