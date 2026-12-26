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
    // while another card is held. A line the file already has gets its numbers filled in, unless the entry is an extra line; any other is added.
    public static class SkillFollowUps
    {
        private const short Enlightenment = 689;
        private const short OpportunityToAttack = 703;
        private const short BoundByMoonlight = 699;
        private const short BoundByFullMoonLight = 700;
        private const short SpiritAbsorption = 596;
        private const short LotusFlower = 974;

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
            // Under an Opportunity to Attack, Lunar Slice also steals 75 MP per level of its caster.
            [1612] = [new(BCardEffect.DrainAndStealLeechEnemyMp, 100, 75, OpportunityToAttack, IsExtraLine: true, IsSecondLevelScaled: true)],
            [1613] = [new(BCardEffect.ArmourPiercingOnAttackWhileActive, OpportunityToAttack, BoundByFullMoonLight)],
            [1614] =
            [
                new(BCardEffect.TriggerBoundByFullMoonLight, BoundByMoonlight, BoundByFullMoonLight),
                new(BCardEffect.ArmourPiercingOnAttackWhileActive, OpportunityToAttack, 692),
            ],
            // Lotus Leap is ready again at once and Lotus Seed grows two more flowers, both under an Opportunity to Attack.
            [1617] = [new(BCardEffect.SkillCooldownResetChance, 100, 1617, OpportunityToAttack)],
            [1618] = [new(BCardEffect.SummonsSummons, 2, LotusFlower, OpportunityToAttack, IsExtraLine: true)],
            // The Pet Trainer's Whip weakens an animal but never kills it.
            [1786] = [new(BCardEffect.NoDefeatAndNoDamageDecreaseHpNoKill, 0, 0)],
        };
    }

    public sealed record SkillFollowUp(BCardEffect Effect, int FirstData, int SecondData, int ThirdData = 0,
        bool IsExtraLine = false, bool IsSecondLevelScaled = false);
}
