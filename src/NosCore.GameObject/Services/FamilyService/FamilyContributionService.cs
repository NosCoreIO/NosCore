//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.FamilyExperienceService;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.Enumerations.Interaction;
using Act4RaidType = NosCore.Packets.Enumerations.Act4RaidType;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.FamilyHub;

namespace NosCore.GameObject.Services.FamilyService
{
    public class FamilyContributionService(IFamilyLogService familyLogService, IFamilyHub familyHub,
        IPenaltyService penaltyService, IFamilyExperienceService familyExperienceService) : IFamilyContributionService
    {
        public async Task CharacterLevelledUpAsync(long familyId, long characterId, string characterName,
            byte previousLevel, byte level, bool boosted)
        {
            await familyLogService.AddLevelUpsAsync(familyId, characterName, previousLevel, level);

            for (var reached = previousLevel + 1; reached <= level; reached++)
            {
                if (familyExperienceService.GetLevelUpExperience((byte)reached) is > 0 and var earned
                    && !await ExperienceEarnedAsync(familyId, characterId, characterName, earned, boosted))
                {
                    return;
                }
            }
        }

        public Task ChampionLevelledUpAsync(long familyId, string characterName, byte previousLevel, byte level) =>
            familyLogService.AddChampionLevelUpsAsync(familyId, characterName, previousLevel, level);

        public async Task<bool> ExperienceEarnedAsync(long familyId, long characterId, string characterName, int experience,
            bool boosted)
        {
            if (await penaltyService.IsRunningForCharacterAsync(characterId, PenaltyType.BlockFExp))
            {
                return false;
            }

            if (boosted)
            {
                experience *= familyExperienceService.BoostMultiplier;
            }

            try
            {
                return await familyHub.AddExperienceAsync(familyId, characterId, characterName, experience) != null;
            }
            catch (MasterUnavailableException)
            {
                return false;
            }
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
            CreditAsync(() => familyHub.AdvanceQuestsAsync(familyId, characterId, objective, 1, parameter));

        private Task AdvanceMembersAsync(long familyId, IReadOnlyCollection<long> characterIds, FamilyQuestObjective objective,
            int? parameter = null) =>
            characterIds.Count == 0
                ? Task.CompletedTask
                : CreditAsync(() => familyHub.AdvanceMembersQuestsAsync(familyId, [.. characterIds], objective, parameter));

        // The family's share comes after what its member did, so a master that does not answer must not stop the member's own steps.
        private static async Task CreditAsync(Func<Task> credit)
        {
            try
            {
                await credit();
            }
            catch (MasterUnavailableException)
            {
            }
        }
    }
}
