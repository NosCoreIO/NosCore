//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Family;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.Parser.Parsers
{
    // What each family bonus does, written as BCards on its prize item. The bonus items carry no BCards in
    // Item.dat: each value is the one its English description gives, as the BCard.dat line that says the
    // same thing. A bonus whose sentence has no BCard line NosCore reads yet (the Celestial
    // Spire Catacombs, ...) is left out and grants nothing.
    public static class FamilyBonusCards
    {
        public static readonly IReadOnlyDictionary<FamilyBonus, FamilyBonusCard[]> All = new Dictionary<FamilyBonus, FamilyBonusCard[]>
        {
            // "Skill mana is reduced by 10%. (Includes magic.)"
            [FamilyBonus.ReducedSkillManaConsumption] = [new(BCardEffect.CastingManaForSkillsDecreased, [10])],
            // "Dodge is increased by 50."
            [FamilyBonus.Dodge] = [new(BCardEffect.DodgeAndDefencePercentDodgeIncreased, [50])],
            // "Increases hit rate of all attacks by 50."
            [FamilyBonus.HitRate] = [new(BCardEffect.TargetAllHitRateIncreased, [50])],
            // "Increases max. MP by 2500."
            [FamilyBonus.MaxMp] = [new(BCardEffect.MaxHpmpMaximumMpIncreased, [2500])],
            // "Increases experience earned by 3%."
            [FamilyBonus.Experience] = [new(BCardEffect.ItemExpIncreased, [3])],
            // "Increases all defences by 100."
            [FamilyBonus.Defence] = [new(BCardEffect.DefenceAllIncreased, [100])],
            // "Critical damage taken is reduced by 10%."
            [FamilyBonus.IncomingCriticalDamage] = [new(BCardEffect.CriticalDamageFromCriticalDecreased, [10])],
            // "There's a 3% chance that you won't receive any debuffs up to level 4."
            [FamilyBonus.DebuffProtection] = [new(BCardEffect.DebuffResistanceNeverBadEffectChance, [4], SecondData: 3)],
            // "Increases max. HP by 2500."
            [FamilyBonus.MaxHp] = [new(BCardEffect.MaxHpmpMaximumHpIncreased, [2500])],
            // "Increases Gold earned by 2%."
            [FamilyBonus.Gold] = [new(BCardEffect.ItemIncreaseEarnedGold, [2])],
            [FamilyBonus.GoldFromGlacerus] = [new(BCardEffect.ItemIncreaseEarnedGold, [2])],
            // "Increases critical hit chance by 2%. Increases magic attack power by 100."
            [FamilyBonus.CriticalChanceAndMagicAttack] =
                [new(BCardEffect.CriticalInflictingIncreased, [2]), new(BCardEffect.AttackPowerMagicalAttacksIncreased, [100])],
            // "Increases critical damage by 10%. Increases magic attack power by 100."
            [FamilyBonus.CriticalDamageAndMagicAttack] =
                [new(BCardEffect.CriticalDamageIncreased, [10]), new(BCardEffect.AttackPowerMagicalAttacksIncreased, [100])],
            // "Increases the equipped fairy's element by 5."
            [FamilyBonus.FairyElement] = [new(BCardEffect.IncreaseFairyElement, [5])],
            // "Reduces your opponent's elemental resistance by 1."
            [FamilyBonus.EnemyElementalResistance] = [new(BCardEffect.EnemyElementResistanceAllDecreased, [1])],
            // "Increases champion XP by 3%."
            [FamilyBonus.ChampionExperience] = [new(BCardEffect.IncreaseHeroXpReceived, [3])],
            // "Damage to demons is increased by 3%."
            [FamilyBonus.DamageToDemons] = [new(BCardEffect.IncreaseDamageToDemon, [3])],
            // "Damage to angels is increased by 3%."
            [FamilyBonus.DamageToAngels] = [new(BCardEffect.IncreaseDamageToAngel, [3])],
            // "Damage to high-level dragons is increased by 2%."
            [FamilyBonus.DamageToHighLevelDragons] = [new(BCardEffect.HugeSnowmanHighLevelDragonDamageIncreased, [2])],
            [FamilyBonus.DamageToHighLevelDragonsFromAlzanor] = [new(BCardEffect.HugeSnowmanHighLevelDragonDamageIncreased, [2])],
            // "Increases all attacks by 100."
            [FamilyBonus.Attack] = [new(BCardEffect.AttackPowerAllAttacksIncreased, [100])],
            // "Fire resistance is increased by 1." up to 5 at Level 5, and the same for the other three.
            [FamilyBonus.AncientFireResistance] = [new(BCardEffect.ElementResistanceFireIncreased, [1, 2, 3, 4, 5])],
            [FamilyBonus.AncientShadowResistance] = [new(BCardEffect.ElementResistanceDarkIncreased, [1, 2, 3, 4, 5])],
            [FamilyBonus.AncientWaterResistance] = [new(BCardEffect.ElementResistanceWaterIncreased, [1, 2, 3, 4, 5])],
            [FamilyBonus.AncientLightResistance] = [new(BCardEffect.ElementResistanceLightIncreased, [1, 2, 3, 4, 5])],
            // "Increases family members' defence by 3%", 8% at Level 2, 12% at Level 3.
            [FamilyBonus.ExplorerDefence] = [new(BCardEffect.DodgeAndDefencePercentDefenceIncreased, [3, 8, 12])],
            // "Increases all family members' attack power by 3%", 5% at Level 2, 7% at Level 3.
            [FamilyBonus.ExplorerAttack] = [new(BCardEffect.ItemAttackIncreased, [3, 5, 7])],
            // "Increases all pet and partners' elemental resistances by 10. Increases pet and partners' HP by 10%."
            [FamilyBonus.NosMateResistanceAndHp] =
                [new(BCardEffect.ElementResistanceAllIncreased, [10]), new(BCardEffect.MaxHpmpIncreasesMaximumHp, [10])],
        };

        // Bonuses no BCard line describes: the number the service reads, kept as the prize item's effect value.
        public static readonly IReadOnlyDictionary<FamilyBonus, int[]> EffectValues = new Dictionary<FamilyBonus, int[]>
        {
            // "Increases the chance to resurrect without using a Guardian Angel by 10%", 20% at Level 2.
            [FamilyBonus.GuardianAngelPreservation] = [10, 20],
        };

        public static int? EffectValueOf(FamilyBonus bonus, byte level) =>
            EffectValues.TryGetValue(bonus, out var values) && level < values.Length ? values[level] : null;

        /// <summary>A single value holds at every level; a level past the end of a longer list grants nothing.</summary>
        public static IEnumerable<(BCardEffect Effect, int FirstData, int SecondData)> Of(FamilyBonus bonus, byte level) =>
            (All.TryGetValue(bonus, out var cards) ? cards : [])
            .Where(card => card.FirstDataByLevel.Length == 1 || level < card.FirstDataByLevel.Length)
            .Select(card => (card.Effect, card.FirstDataByLevel.Length == 1 ? card.FirstDataByLevel[0] : card.FirstDataByLevel[level], card.SecondData));
    }

    /// <param name="FirstDataByLevel">Indexed by the bonus level, 0 for "Level 1".</param>
    public sealed record FamilyBonusCard(BCardEffect Effect, int[] FirstDataByLevel, int SecondData = 0);
}
