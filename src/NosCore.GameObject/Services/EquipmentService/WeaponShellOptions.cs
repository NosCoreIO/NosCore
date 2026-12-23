//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.EquipmentService;

// What the shell options on a main or secondary weapon add to its wearer.
public static class WeaponShellOptions
{
    public static EquipmentStats Add(EquipmentStats stats, IReadOnlyCollection<EquipmentOptionDto> options,
        List<BCardDto> bcards, List<RaceDamage> raceDamage)
    {
        bcards.AddRange(options.Select(Card).OfType<BCardDto>());
        raceDamage.AddRange(options.SelectMany(RaceDamage));
        bcards.AddRange(options.Select(HitCard).OfType<BCardDto>());
        return stats with
        {
            MpConsumptionDecrease = stats.MpConsumptionDecrease
                + options.Where(o => o.WeaponShell() == WeaponShellOptionType.ReducedMpConsumption).Sum(o => o.Value),
            MapBossDamagePercent = stats.MapBossDamagePercent
                + options.Where(o => o.WeaponShell() == WeaponShellOptionType.IncreasedDamageToMapBosses).Sum(o => o.Value),
            PvpShell = AddPvp(stats.PvpShell, options),
            KillRecovery = AddKillRecovery(stats.KillRecovery, options),
            UninterruptedCasting = stats.UninterruptedCasting
                || options.Any(o => o.WeaponShell() == WeaponShellOptionType.UndisturbedWhenCasting),
        };
    }

    // The SL options raise the specialist card and the race options go to RaceDamage instead.
    // The debuff options carry a card as well as a chance, so WeaponShellHitCard builds them.
    private static BCardDto? Card(EquipmentOptionDto option) => EquipmentOptions.Card(option, option.WeaponShell() switch
    {
        WeaponShellOptionType.EnhancedDamage => BCardEffect.AttackPowerAllAttacksIncreased,
        WeaponShellOptionType.IncreasedDamage => BCardEffect.IncreaseAllAttack,
        WeaponShellOptionType.IncreasedCriticalChance => BCardEffect.CriticalInflictingIncreased,
        WeaponShellOptionType.IncreasedCriticalDamage => BCardEffect.CriticalDamageIncreased,
        WeaponShellOptionType.IncreasedFireElement => BCardEffect.ElementFireIncreased,
        WeaponShellOptionType.IncreasedWaterElement => BCardEffect.ElementWaterIncreased,
        WeaponShellOptionType.IncreasedLightElement => BCardEffect.ElementLightIncreased,
        WeaponShellOptionType.IncreasedShadowElement => BCardEffect.ElementDarkIncreased,
        WeaponShellOptionType.IncreasedAllElements => BCardEffect.ElementAllIncreased,
        // The option itself has no value; the shell upgrades add this.
        WeaponShellOptionType.UndisturbedWhenCasting => BCardEffect.MaxHpmpMaximumMpIncreased,
        WeaponShellOptionType.IncreasedGold => BCardEffect.ItemIncreaseEarnedGold,
        WeaponShellOptionType.IncreasedCombatExperience => BCardEffect.ItemExpIncreased,
        WeaponShellOptionType.IncreasedJobExperience => BCardEffect.IncreaseJXpGain,
        WeaponShellOptionType.PvpIncreasedDamage => BCardEffect.LeonaPassiveSkillAttackIncreasedInPvp,
        _ => null,
    });

    // The PvP damage option is a plain PvP attack bonus and goes through WeaponShellBCard.
    private static PvpShellStats AddPvp(PvpShellStats pvp, IReadOnlyCollection<EquipmentOptionDto> options)
    {
        int Sum(WeaponShellOptionType type) => options.Where(o => o.WeaponShell() == type).Sum(o => o.Value);
        bool Has(WeaponShellOptionType type) => options.Any(o => o.WeaponShell() == type);
        var all = Sum(WeaponShellOptionType.PvpReducedEnemyAllResistances);
        return pvp with
        {
            EnemyDefenceReduction = pvp.EnemyDefenceReduction + Sum(WeaponShellOptionType.PvpReducedEnemyDefence),
            EnemyFireResistance = pvp.EnemyFireResistance - Sum(WeaponShellOptionType.PvpReducedEnemyFireResistance) - all,
            EnemyWaterResistance = pvp.EnemyWaterResistance - Sum(WeaponShellOptionType.PvpReducedEnemyWaterResistance) - all,
            EnemyLightResistance = pvp.EnemyLightResistance - Sum(WeaponShellOptionType.PvpReducedEnemyLightResistance) - all,
            EnemyDarkResistance = pvp.EnemyDarkResistance - Sum(WeaponShellOptionType.PvpReducedEnemyShadowResistance) - all,
            AlwaysHits = pvp.AlwaysHits || Has(WeaponShellOptionType.PvpAlwaysHit),
            MpDrain = pvp.MpDrain + Sum(WeaponShellOptionType.PvpDrainMp),
            IgnoresFireResistance = pvp.IgnoresFireResistance || Has(WeaponShellOptionType.PvpIgnoreFireResistance),
            IgnoresWaterResistance = pvp.IgnoresWaterResistance || Has(WeaponShellOptionType.PvpIgnoreWaterResistance),
            IgnoresLightResistance = pvp.IgnoresLightResistance || Has(WeaponShellOptionType.PvpIgnoreLightResistance),
            IgnoresDarkResistance = pvp.IgnoresDarkResistance || Has(WeaponShellOptionType.PvpIgnoreShadowResistance),
            OccasionalDamagePercent = pvp.OccasionalDamagePercent + Sum(WeaponShellOptionType.PvpDamageAtFifteenPercent),
        };
    }

    private static KillRecovery AddKillRecovery(KillRecovery recovery, IReadOnlyCollection<EquipmentOptionDto> options)
    {
        int Sum(WeaponShellOptionType type) => options.Where(o => o.WeaponShell() == type).Sum(o => o.Value);
        return recovery with
        {
            Hp = recovery.Hp + Sum(WeaponShellOptionType.HpRecoveryPerKill),
            Mp = recovery.Mp + Sum(WeaponShellOptionType.MpRecoveryPerKill),
            SpPoints = recovery.SpPoints + Sum(WeaponShellOptionType.SpRecoveryPerKill),
        };
    }

    // The levelled groups split plants, animals and monsters by RaceType; the other options name a
    // whole group. Vampires are counted as undead because they share its group.
    private static IEnumerable<RaceDamage> RaceDamage(EquipmentOptionDto option)
    {
        IEnumerable<RaceDamage> Levelled(MonsterRaceType type) =>
        [
            new(MonsterRace.LowLevel, (byte)type, option.Value),
            new(MonsterRace.HighLevel, (byte)type, option.Value),
        ];

        return option.WeaponShell() switch
        {
            WeaponShellOptionType.IncreasedDamageToPlants => Levelled(MonsterRaceType.Plant),
            WeaponShellOptionType.IncreasedDamageToAnimals => Levelled(MonsterRaceType.Animal),
            WeaponShellOptionType.IncreasedDamageToMonsters => Levelled(MonsterRaceType.Monster),
            WeaponShellOptionType.IncreasedDamageToUndead => [new(MonsterRace.Undead, null, option.Value)],
            WeaponShellOptionType.IncreasedDamageToSmallAnimals => [new(MonsterRace.Furry, null, option.Value)],
            _ => [],
        };
    }

    // The equipment family of each debuff: Minor Bleeding, Bleeding and Heavy Bleeding are cards
    // 189 to 191, Blackout and Deadly Blackout 196 and 197, Freeze 200.
    private static BCardDto? HitCard(EquipmentOptionDto option)
    {
        short? card = option.WeaponShell() switch
        {
            WeaponShellOptionType.MinorBleeding => 189,
            WeaponShellOptionType.Bleeding => 190,
            WeaponShellOptionType.HeavyBleeding => 191,
            WeaponShellOptionType.Blackout => 196,
            WeaponShellOptionType.DeadlyBlackout => 197,
            WeaponShellOptionType.Freeze => 200,
            _ => null,
        };
        return card is { } id
            ? new BCardDto
            {
                Type = BCardEffect.ChanceCausingXBuffOnEnemyOnAttack.Type(),
                SubType = BCardEffect.ChanceCausingXBuffOnEnemyOnAttack.SubType(),
                FirstData = option.Value,
                SecondData = id,
            }
            : null;
    }
}
