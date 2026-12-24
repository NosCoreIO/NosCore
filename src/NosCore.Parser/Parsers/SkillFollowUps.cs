//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.Parser.Parsers
{
    // Lines Skill.dat leaves out of a skill, or leaves without their card numbers: mostly cards a skill hands out only
    // while another card is held. A line the file already has gets its numbers filled in; any other is added.
    public static class SkillFollowUps
    {
        private const short Enlightenment = 689;
        private const short OpportunityToAttack = 703;
        private const short BoundByMoonlight = 699;
        private const short BoundByFullMoonLight = 700;
        private const short SpiritAbsorption = 596;

        public static readonly IReadOnlyDictionary<short, SkillFollowUp[]> BySkillVNum = new Dictionary<short, SkillFollowUp[]>
        {
            // Cast Line (Pro) doubles the size of every other fish.
            [1009] = [new(BCardEffect.FishingFishSizeIncreasedChance, 50, 100)],
            // Time Twister spends the absorbed spirit; both of its lines look for it.
            [1177] =
            [
                new(BCardEffect.AbsorbedSpiritApplyEffectIfPresent, 100, 599, SpiritAbsorption),
                new(BCardEffect.AbsorbedSpiritApplyEffectIfNotPresent, 100, 598, SpiritAbsorption),
            ],
            [1609] = [new(BCardEffect.BuffSkillBooster, Enlightenment, 704)],
            [1610] = [new(BCardEffect.BuffSkillBooster, Enlightenment, 705)],
            [1611] = [new(BCardEffect.AbsorbedSpiritTriggersWhenActive, OpportunityToAttack, 698)],
            [1613] = [new(BCardEffect.ArmourPiercingOnAttackWhileActive, OpportunityToAttack, BoundByFullMoonLight)],
            [1614] =
            [
                new(BCardEffect.TriggerBoundByFullMoonLight, BoundByMoonlight, BoundByFullMoonLight),
                new(BCardEffect.ArmourPiercingOnAttackWhileActive, OpportunityToAttack, 692),
            ],
            // The Pet Trainer's Whip weakens an animal but never kills it.
            [1786] = [new(BCardEffect.NoDefeatAndNoDamageDecreaseHpNoKill, 0, 0)],
        };
    }

    public sealed record SkillFollowUp(BCardEffect Effect, int FirstData, int SecondData, int ThirdData = 0);
}
