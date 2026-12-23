//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NosCore.Algorithm.RuneCarvingService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ServerPackets.Inventory;

namespace NosCore.GameObject.Services.RuneService;

public sealed class RuneEffectService(IRuneCarvingService runeCarvingService, ICardCatalog cardCatalog)
    : IRuneEffectService, ISingletonService
{
    private const int ResistedDebuffLevel = 4;
    private const int KnockBackFields = 4;
    private const int Always = 100;

    private static readonly FrozenDictionary<RuneType, BCardEffect> Effects = new Dictionary<RuneType, BCardEffect>
        {
            [RuneType.WeaponAttackIncreased] = BCardEffect.AttackPowerAllAttacksIncreased,
            [RuneType.WeaponHitRateIncreased] = BCardEffect.TargetAllHitRateIncreased,
            [RuneType.WeaponConcentrationIncreased] = BCardEffect.TargetMagicalConcentrationIncreased,
            [RuneType.WeaponMonsterDamageIncreased] = BCardEffect.TargetDamageToMonstersIncreased,
            [RuneType.WeaponSpecialistElementIncreased] = BCardEffect.IncreaseSLElement,
            [RuneType.WeaponFairyElementIncreased] = BCardEffect.IncreaseFairyElement,
            [RuneType.WeaponDragonDamageIncreased] = BCardEffect.HugeSnowmanHighLevelDragonDamageIncreased,
            [RuneType.WeaponCriticalChanceIncreased] = BCardEffect.CriticalInflictingIncreased,
            [RuneType.WeaponSpecialistAttackIncreased] = BCardEffect.IncreaseSLDamage,
            [RuneType.WeaponHitRateIncreasedPercent] = BCardEffect.IncreaseHitRate,
            [RuneType.WeaponConcentrationIncreasedPercent] = BCardEffect.IncreaseConcentration,
            [RuneType.WeaponAttackIncreasedPercent] = BCardEffect.ItemAttackIncreased,
            [RuneType.WeaponNosMateAttackIncreased] = BCardEffect.MateAttackIncreased,
            [RuneType.WeaponAct8DamageIncreased] = BCardEffect.DodgeAndDefencePercentAct8MonsterDamageIncreased,
            [RuneType.WeaponCriticalDamageIncreased] = BCardEffect.CriticalDamageIncreased,
            [RuneType.WeaponApocalypsePower] = BCardEffect.ApocalypsePowerChance,
            [RuneType.WeaponReflectionPower] = BCardEffect.ReflectionPowerChance,
            [RuneType.WeaponWolfPower] = BCardEffect.WolfPowerChance,
            [RuneType.WeaponKnockBackPower] = BCardEffect.KnockBackOnAttackChance,
            [RuneType.WeaponExplosionPower] = BCardEffect.ExplosionPowerChance,
            [RuneType.WeaponAgilityPower] = BCardEffect.AgilityPowerChance,
            [RuneType.WeaponLightningPower] = BCardEffect.LightningPowerChance,
            [RuneType.WeaponCursePower] = BCardEffect.CursePowerChance,
            [RuneType.WeaponBearPower] = BCardEffect.BearPowerChance,
            [RuneType.WeaponFrostPower] = BCardEffect.FrostPowerChance,
            [RuneType.ArmorSpecialistHpMpIncreased] = BCardEffect.IncreaseSLHp,
            [RuneType.ArmorSpecialistDefenceIncreased] = BCardEffect.IncreaseSLDefence,
            [RuneType.ArmorResistancesIncreased] = BCardEffect.ElementResistanceAllIncreased,
            [RuneType.ArmorDefenceIncreased] = BCardEffect.DefenceAllIncreased,
            [RuneType.ArmorDefenceIncreasedPercent] = BCardEffect.DodgeAndDefencePercentDefenceIncreased,
            [RuneType.ArmorHpIncreasedPercent] = BCardEffect.MaxHpmpIncreasesMaximumHp,
            [RuneType.ArmorMpIncreasedPercent] = BCardEffect.MaxHpmpIncreasesMaximumMp,
            [RuneType.ArmorDodgeIncreased] = BCardEffect.DodgeAndDefencePercentDodgeIncreased,
            [RuneType.ArmorDodgeIncreasedPercent] = BCardEffect.DodgeIncreasedPercent,
            [RuneType.ArmorElementalDamageTakenReduced] = BCardEffect.AllElementalDamageReducedChance,
            [RuneType.ArmorCriticalDamageTakenReduced] = BCardEffect.CriticalDamageFromCriticalDecreased,
            [RuneType.ArmorCriticalChanceTakenReduced] = BCardEffect.CriticalReceivingDecreased,
            [RuneType.ArmorDebuffResistance] = BCardEffect.DebuffResistanceNeverBadEffectChance,
            [RuneType.ArmorCleansingArmourPower] = BCardEffect.CleansingArmourPowerChance,
            [RuneType.ArmorRegenerationPower] = BCardEffect.RegenerationPowerChance,
            [RuneType.ArmorFlamePower] = BCardEffect.FlamePowerChance,
            [RuneType.ArmorPurityPower] = BCardEffect.PurityPowerChance,
            [RuneType.ArmorResistancePower] = BCardEffect.ResistancePowerChance,
            [RuneType.ArmorBloodPower] = BCardEffect.BloodPowerChance,
            [RuneType.ArmorConversionPower] = BCardEffect.ConversionPowerChance,
            [RuneType.ArmorUnyieldingPower] = BCardEffect.UnyieldingPowerChance,
            [RuneType.ArmorInstinctPower] = BCardEffect.InstinctPowerChance,
            [RuneType.ArmorHealingPower] = BCardEffect.HealingPowerChance,
        }.ToFrozenDictionary();

    public IReadOnlyList<BCardDto> GetEffects(WearableInstance gear) =>
        gear.IsRuneDamaged ? [] : (gear.Runes ?? []).Select(ToCard).ToList();

    public List<EInfoRuneSubPacket> Describe(WearableInstance gear) => (gear.Runes ?? []).Select(Describe).ToList();

    public EInfoRuneSubPacket? DescribeNewest(WearableInstance gear) =>
        gear.Runes?.Find(r => r.IsNewest) is { } newest ? Describe(newest) : null;

    private EInfoRuneSubPacket Describe(CarvedRune rune)
    {
        var card = ToCard(rune);
        // The client's data numbers a type's effects from 0 and turns the value of the lowering ones negative.
        var lowers = card.SubType % 10 == 2;
        return new EInfoRuneSubPacket
        {
            Type = (byte)card.Type,
            SubType = (byte)(card.SubType / 10 - 1),
            FirstData = lowers ? -card.FirstData : card.FirstData,
            SecondData = card.SecondData,
            Level = rune.Level,
            IsNewest = rune.IsNewest,
        };
    }

    private BCardDto ToCard(CarvedRune rune)
    {
        var effect = Effects[rune.Type];
        var value = runeCarvingService.GetValue(rune.Type, rune.Level);
        (int First, int Second) values = rune.Type switch
        {
            RuneType.ArmorDebuffResistance => (ResistedDebuffLevel, value),
            RuneType.ArmorElementalDamageTakenReduced => (Always, value),
            RuneType.WeaponKnockBackPower => (value, KnockBackFields),
            _ => (value, cardCatalog.GetRunePowerCard(rune.Type, rune.Level)?.CardId ?? 0),
        };
        return new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = values.First, SecondData = values.Second };
    }
}
