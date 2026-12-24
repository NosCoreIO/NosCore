//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.FamilyService
{
    public interface IFamilyContributionService
    {
        /// <summary>
        /// What a member earns for the family, whatever earned it: added on the master, written to the
        /// history under the member's name and shown to every online member.
        /// </summary>
        /// <returns>false when the character is not in that family or nothing was stored.</returns>
        Task<bool> ExperienceEarnedAsync(long familyId, long characterId, string characterName, int experience, bool boosted);

        Task CharacterLevelledUpAsync(long familyId, long characterId, string characterName, byte previousLevel, byte level,
            bool boosted);

        Task ChampionLevelledUpAsync(long familyId, string characterName, byte previousLevel, byte level);

        Task DailyMessageWrittenAsync(long familyId);

        Task InstantCombatWonAsync(long familyId, long characterId);

        Task GlacernonEnemyDefeatedAsync(long familyId, long characterId);

        // Once per family taking part in the run, however many of its members finished it.
        // Helpers are the winners who helped in the raid above its recommended level, once a day per raid.
        Task RaidWonAsync(long familyId, IReadOnlyCollection<long> characterIds, IReadOnlyCollection<long> helperIds, short raidId,
            bool isHeroic, bool withoutLoss, bool bossInFiveMinutes);

        // Every member who stayed to the end completed the battle, a draw included; only the winning team won it.
        Task RainbowBattleEndedAsync(long familyId, IReadOnlyCollection<long> finisherIds, IReadOnlyCollection<long> winnerIds);

        Task GlacernonRaidWonAsync(long familyId, Act4RaidType raid, bool inTenMinutes, bool withoutLoss);
    }
}
