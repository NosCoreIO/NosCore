//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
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
            IOptions<WorldConfiguration> worldConfiguration, IPenaltyService penaltyService)
        : ITimeSpaceClearRewardService
    {
        public async Task PayAsync(PlayerComponentBundle character, ScriptedInstanceDefinition definition, int monstersKilled)
        {
            if (definition.Reputation > 0)
            {
                await character.GainReputationAsync(penaltyService, definition.Reputation);
            }

            await GiveGoldAsync(character, definition.GoldFor(monstersKilled));
            if (definition.FamilyExperience > 0 && character.Family is { } family)
            {
                await familyContributionService.ExperienceEarnedAsync(family.FamilyId, character.CharacterId,
                    character.Name, definition.FamilyExperience, character.HasFamilyExperienceBooster);
            }
        }

        private async Task GiveGoldAsync(PlayerComponentBundle character, long amount)
        {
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
