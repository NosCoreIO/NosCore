//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.Parser.Parsers
{
    // Lines Skill.dat leaves out of a skill, or leaves without their card numbers: mostly cards a skill hands out only
    // while another card is held. A line the file already has gets its numbers filled in, unless the entry is an extra line; any other is added.
    // The skills whose cooldown nothing shortens say so only in the client, so they are listed here too.
    public static class SkillFollowUps
    {
        private const short Enlightenment = 689;
        private const short OpportunityToAttack = 703;
        private const short BoundByMoonlight = 699;
        private const short BoundByFullMoonLight = 700;
        private const short SpiritAbsorption = 596;
        private const short LotusFlower = 974;

        private static readonly IReadOnlyDictionary<short, SkillFollowUp[]> BySkillVNum = new Dictionary<short, SkillFollowUp[]>
        {
            // Cast Line (Pro) doubles the size of every other fish.
            [1009] = [new(BCardEffect.FishingFishSizeIncreasedChance, 50, 100)],
            // The two follow-ups of Lightning Reload name each other, and so do Blade Changer's: a chain has three of them, or five.
            [1122] = [new(BCardEffect.MeditationSkillCausingChance, 100, 1125, 3)],
            [1136] = [new(BCardEffect.MeditationSkillCausingChance, 100, 1139, 5)],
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

        private static readonly FrozenSet<short> FixedCooldowns = FrozenSet.ToFrozenSet<short>(
        [
            209, 235, 236, 237, 368, 389, 460, 651, 815, 817, 845, 849,
            893, 894, 903, 909, 938, 947, 967, 1062, 1076, 1098, 1119, 1122,
            1135, 1136, 1137, 1177, 1191, 1192, 1193, 1194, 1195, 1327, 1332, 1347,
            1396, 1613, 1621, 1648, 1728, 1737, 1747, 1753, 1755, 1765, 1787, 1791,
            1857, 1861, 1864, 1874, 1876, 1958, 1960, 1965, 1969, 1979, 1980, 1983,
            1984, 1985, 1990, 1992, 1993, 2011,
        ]);

        private static readonly SkillFollowUp FixedCooldown = new(BCardEffect.SpecialDamageAndExplosionsCooldownNotReducible, 0, 0);

        public static IEnumerable<SkillFollowUp> Of(short skillVNum)
        {
            var followUps = BySkillVNum.GetValueOrDefault(skillVNum, []);
            return FixedCooldowns.Contains(skillVNum) ? followUps.Append(FixedCooldown) : followUps;
        }
    }

    public sealed record SkillFollowUp(BCardEffect Effect, int FirstData, int SecondData, int ThirdData = 0,
        bool IsExtraLine = false, bool IsSecondLevelScaled = false);
}
