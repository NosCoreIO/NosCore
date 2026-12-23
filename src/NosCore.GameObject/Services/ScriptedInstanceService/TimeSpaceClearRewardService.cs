//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
using NosCore.Algorithm.ReputationService;
using NosCore.Core.Configuration;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    public class TimeSpaceClearRewardService(IFamilyContributionService familyContributionService,
            IOptions<WorldConfiguration> worldConfiguration, IPenaltyService penaltyService,
            IReputationService reputationService)
        : ITimeSpaceClearRewardService
    {
        public Task PayReputationAsync(PlayerComponentBundle character, ScriptedInstanceDefinition definition, byte levelPenalty)
        {
            var amount = ReputationFor(character, definition, levelPenalty);
            return amount > 0 ? character.GainReputationAsync(penaltyService, amount) : Task.CompletedTask;
        }

        private long ReputationFor(PlayerComponentBundle character, ScriptedInstanceDefinition definition, byte levelPenalty) =>
            character.CompletedTimeSpaces?.Contains(definition.Id) == true
                ? reputationService.GetRepeatClearReputation(definition.Reputation, levelPenalty)
                : definition.Reputation;

        public Task PayFamilyExperienceAsync(PlayerComponentBundle character, ScriptedInstanceDefinition definition) =>
            definition.FamilyExperience > 0 && character.Family is { } family
                ? familyContributionService.ExperienceEarnedAsync(family.FamilyId, character.CharacterId,
                    character.Name, definition.FamilyExperience, character.HasFamilyExperienceBooster)
                : Task.CompletedTask;

        public async Task PayGoldAsync(PlayerComponentBundle character, ScriptedInstanceDefinition definition, int monstersKilled)
        {
            var amount = definition.GoldFor(monstersKilled);
            var gold = Math.Min(amount, Math.Max(0, worldConfiguration.Value.MaxGoldAmount - character.Gold));
            if (gold <= 0)
            {
                return;
            }

            character.Gold += gold;
            await character.SendPacketAsync(character.GenerateGold());
            await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow,
                Game18NConstString.RewardForCompletion, 4, gold));
        }
    }
}
