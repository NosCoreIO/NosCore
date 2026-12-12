//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.Enumerations.Interaction;
using Act4RaidType = NosCore.Packets.Enumerations.Act4RaidType;
using NosCore.GameObject.InterChannelCommunication.Hubs.FamilyHub;

namespace NosCore.GameObject.Services.FamilyService
{
    public class FamilyContributionService(IFamilyLogService familyLogService, IFamilyHub familyHub,
        IPenaltyService penaltyService) : IFamilyContributionService
    {
        // A history trace holds experience lines of 1 000, 5 000, 10 000, 50 000 and 100 000 only, and
        // none of 600, 800 or 1 200 beside its level 30, 40 and 60 lines, so this amount is suspect.
        private const int ExperiencePerLevel = 20;

        // "Increases FXP earned by 100%."
        private const int FamilyExperienceBoost = 2;

        private static bool IsRewardedLevel(int level) => level > 20 && level % 10 == 0;

        public async Task CharacterLevelledUpAsync(long familyId, long characterId, string characterName,
            byte previousLevel, byte level, bool boosted)
        {
            await familyLogService.AddLevelUpsAsync(familyId, characterName, previousLevel, level);

            for (var reached = previousLevel + 1; reached <= level; reached++)
            {
                if (IsRewardedLevel(reached)
                    && !await ExperienceEarnedAsync(familyId, characterId, characterName, ExperiencePerLevel * reached, boosted))
                {
                    return;
                }
            }
        }

        public async Task<bool> ExperienceEarnedAsync(long familyId, long characterId, string characterName, int experience,
            bool boosted)
        {
            if (await penaltyService.IsRunningForCharacterAsync(characterId, PenaltyType.BlockFExp))
            {
                return false;
            }

            if (boosted)
            {
                experience *= FamilyExperienceBoost;
            }

            return await familyHub.AddExperienceAsync(familyId, characterId, characterName, experience) != null;
        }

        public Task DailyMessageWrittenAsync(long familyId) => AdvanceAsync(familyId, null, FamilyQuestObjective.DailyMessage);

        public Task InstantCombatWonAsync(long familyId, long characterId) =>
            AdvanceAsync(familyId, characterId, FamilyQuestObjective.InstantCombat);

        public Task GlacernonEnemyDefeatedAsync(long familyId, long characterId) =>
            AdvanceAsync(familyId, characterId, FamilyQuestObjective.GlacernonEnemy);

        // The history's raid line is for Glacernon family raids, so an ordinary raid only counts towards the missions.
        // "Complete a hardcore raid of your choice without any members dying": any heroic raid, so no raid parameter.
        public async Task RaidWonAsync(long familyId, IReadOnlyCollection<long> characterIds, IReadOnlyCollection<long> helperIds,
            short raidId, bool isHeroic, bool withoutLoss, bool bossInFiveMinutes)
        {
            await AdvanceMembersAsync(familyId, characterIds, isHeroic ? FamilyQuestObjective.HeroicRaid : FamilyQuestObjective.Raid, raidId);
            if (isHeroic && withoutLoss)
            {
                await AdvanceMembersAsync(familyId, characterIds, FamilyQuestObjective.HeroicRaidWithoutLoss);
            }

            if (isHeroic && bossInFiveMinutes)
            {
                await AdvanceMembersAsync(familyId, characterIds, FamilyQuestObjective.HeroicRaidBossInFiveMinutes);
            }

            await AdvanceMembersAsync(familyId, helperIds, FamilyQuestObjective.RaidHelper);
        }

        public async Task RainbowBattleEndedAsync(long familyId, IReadOnlyCollection<long> finisherIds, IReadOnlyCollection<long> winnerIds)
        {
            await AdvanceMembersAsync(familyId, finisherIds, FamilyQuestObjective.RainbowBattle);
            await AdvanceMembersAsync(familyId, winnerIds, FamilyQuestObjective.RainbowBattleWon);
        }

        // One win per family run, whoever of the family is still inside.
        public async Task GlacernonRaidWonAsync(long familyId, Act4RaidType raid, bool inTenMinutes, bool withoutLoss)
        {
            await familyLogService.AddAsync(familyId, FamilyLogType.RaidWon, (byte)raid);
            await AdvanceAsync(familyId, null, FamilyQuestObjective.GlacernonRaid);
            await AdvanceAsync(familyId, null, FamilyQuestObjective.GlacernonRaidBoss, (int)raid);
            if (inTenMinutes)
            {
                await AdvanceAsync(familyId, null, FamilyQuestObjective.GlacernonRaidInTenMinutes);
            }

            if (withoutLoss)
            {
                await AdvanceAsync(familyId, null, FamilyQuestObjective.GlacernonRaidWithoutLoss);
            }
        }

        private Task AdvanceAsync(long familyId, long? characterId, FamilyQuestObjective objective, int? parameter = null) =>
            familyHub.AdvanceQuestsAsync(familyId, characterId, objective, 1, parameter);

        private Task AdvanceMembersAsync(long familyId, IReadOnlyCollection<long> characterIds, FamilyQuestObjective objective,
            int? parameter = null) =>
            characterIds.Count == 0
                ? Task.CompletedTask
                : familyHub.AdvanceMembersQuestsAsync(familyId, [.. characterIds], objective, parameter);
    }
}
