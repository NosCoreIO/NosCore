//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Frozen;
using System.Collections.Generic;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService;

public enum VitalBar
{
    Hp,
    Mp,
}

// What a line's amount is: fixed, or a percent of the bar's maximum, of what is missing from it or of what is left in it.
public enum VitalBasis
{
    Fixed,
    Maximum,
    Missing,
    Remaining,
}

public readonly record struct VitalEffect(VitalBar Bar, bool Gain, VitalBasis Basis);

// The lines that move a bar by an amount, whether they land with a card, pulse with it or come with a map item.
public static class BCardVitals
{
    private static readonly FrozenDictionary<BCardEffect, VitalEffect> Effects = new Dictionary<BCardEffect, VitalEffect>
    {
        [BCardEffect.HpmpHpRestored] = new(VitalBar.Hp, true, VitalBasis.Fixed),
        [BCardEffect.HpmpHpReduced] = new(VitalBar.Hp, false, VitalBasis.Fixed),
        [BCardEffect.HpmpMpRestored] = new(VitalBar.Mp, true, VitalBasis.Fixed),
        [BCardEffect.HpmpMpReduced] = new(VitalBar.Mp, false, VitalBasis.Fixed),
        [BCardEffect.HealingBurningAndCastingRestoreHp] = new(VitalBar.Hp, true, VitalBasis.Fixed),
        [BCardEffect.HealingBurningAndCastingDecreaseHp] = new(VitalBar.Hp, false, VitalBasis.Fixed),
        [BCardEffect.HealingBurningAndCastingRestoreMp] = new(VitalBar.Mp, true, VitalBasis.Fixed),
        [BCardEffect.HealingBurningAndCastingDecreaseMp] = new(VitalBar.Mp, false, VitalBasis.Fixed),
        [BCardEffect.RecoveryAndDamagePercentHpRecovered] = new(VitalBar.Hp, true, VitalBasis.Maximum),
        [BCardEffect.RecoveryAndDamagePercentHpReduced] = new(VitalBar.Hp, false, VitalBasis.Maximum),
        [BCardEffect.RecoveryAndDamagePercentMpRecovered] = new(VitalBar.Mp, true, VitalBasis.Maximum),
        [BCardEffect.RecoveryAndDamagePercentMpReduced] = new(VitalBar.Mp, false, VitalBasis.Maximum),
        [BCardEffect.HpmpRestoreDecreasedHp] = new(VitalBar.Hp, true, VitalBasis.Missing),
        [BCardEffect.HpmpRestoreDecreasedMp] = new(VitalBar.Mp, true, VitalBasis.Missing),
        [BCardEffect.HpmpDecreaseRemainingHp] = new(VitalBar.Hp, false, VitalBasis.Remaining),
        [BCardEffect.HpmpDecreaseRemainingMp] = new(VitalBar.Mp, false, VitalBasis.Remaining),
    }.ToFrozenDictionary();

    public static bool TryGet(BCardEffect effect, out VitalEffect vital) => Effects.TryGetValue(effect, out vital);

    // A fixed amount scales with the level of whoever applied the line, a percent with the bearer's own level.
    public static long AmountOnce(this VitalEffect vital, BCardDto bCard, IAliveEntity target, int? casterLevel)
    {
        if (vital.Basis == VitalBasis.Fixed)
        {
            return BattleStatsProvider.ScaleByLevel(bCard, casterLevel ?? target.Level);
        }

        var (max, current) = vital.Bar == VitalBar.Hp ? (target.MaxHp, target.Hp) : (target.MaxMp, target.Mp);
        var percent = BattleStatsProvider.ScaleByLevel(bCard, target.Level);
        return vital switch
        {
            // The traces take whole hundredths of the maximum: 10% of 78682 is 7860. The family's share of a NosMate's
            // maximum HP does not count: 10% of 72627, raised from 66025, is 6600.
            { Basis: VitalBasis.Maximum, Gain: false } => (long)(WithoutFamilyShare(max, vital.Bar, target) / 100) * percent,
            { Basis: VitalBasis.Maximum } => (long)max * percent / 100,
            { Basis: VitalBasis.Missing } => (long)(max - current) * percent / 100,
            _ => (long)current * percent / 100,
        };
    }

    private static int WithoutFamilyShare(int max, VitalBar bar, IAliveEntity target) =>
        bar == VitalBar.Hp && target is MateComponentBundle { Mate.FamilyHpPercent: var percent }
            ? (int)(max * 100L / (100 + percent))
            : max;
}

// What several lines add to and take from each bar, each read against the bars as they stood.
public struct VitalTotals
{
    public long HpGain;
    public long HpLoss;
    public long MpGain;
    public long MpLoss;

    public void Add(VitalEffect vital, long amount)
    {
        switch (vital.Bar, vital.Gain)
        {
            case (VitalBar.Hp, true): HpGain += amount; break;
            case (VitalBar.Hp, false): HpLoss += amount; break;
            case (VitalBar.Mp, true): MpGain += amount; break;
            default: MpLoss += amount; break;
        }
    }
}
