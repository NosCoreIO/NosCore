//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.BCardEffects.Gauge;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService;

public sealed class CastTermsService(IHeldEffectService heldEffects, IBuffService buffService, INpcCombatCatalog catalog) : ICastTermsService, ISingletonService
{
    private const int MaximumCooldownDecrease = 80;
    private const int HundredthMilliseconds = 10;

    public int MpCost(IAliveEntity caster, int cost) => cost <= 0 || buffService.KeepsMp(caster)
        ? 0
        : ShareOfCost(cost, 100 + Percent(caster, heldEffects.Of(caster), BCardEffect.CastingManaForSkillsIncreased,
            BCardEffect.CastingManaForSkillsDecreased));

    // Rounded up: in the packet traces 16 % off a skill of 60 MP leaves 51.
    public static int ShareOfCost(int cost, int percent) => (cost * Math.Max(0, percent) + 99) / 100;

    // Clients are told a cooldown in tenths of a second, rounded up.
    public int CooldownMs(IAliveEntity caster, short skillVNum, int milliseconds, AttackKind kind)
    {
        var held = heldEffects.Of(caster);
        var percent = Percent(caster, held, BCardEffect.MoraleSkillCooldownIncreased, BCardEffect.MoraleSkillCooldownDecreased);
        if (kind == AttackKind.Magical)
        {
            percent += Percent(caster, held, BCardEffect.AbsorbedSpiritMagicCooldownIncreased, BCardEffect.AbsorbedSpiritMagicCooldownDecreased);
        }

        var maximumDecrease = catalog.GetSkillBCards(skillVNum).Any(b => b.Effect() == BCardEffect.SpecialDamageAndExplosionsCooldownNotReducible)
            ? 0
            : MaximumCooldownDecrease;
        var tenths = Math.Ceiling(milliseconds * (100 + Math.Max(-maximumDecrease, percent)) / 10000d);
        return (int)tenths * 100;
    }

    // Cards change the wind-up of a skill that has one: by hundredths of a second for its kind of attack (type 75)
    // and by a percentage for all of them (type 18 subtype 1).
    public int CastTimeMs(IAliveEntity caster, int castTime, AttackKind kind)
    {
        var milliseconds = BareCastTimeMs(caster, castTime);
        if (milliseconds == 0)
        {
            return 0;
        }

        int hundredths = 0, percent = 100;
        foreach (var bCard in buffService.GetActiveBuffs(caster).SelectMany(buff => buff.BCards))
        {
            switch (bCard.Effect())
            {
                case BCardEffect.CastingEffectDurationIncreased: percent += bCard.FirstData; break;
                case BCardEffect.JumpBackPushMeleeDurationIncreased when kind == AttackKind.Melee:
                case BCardEffect.JumpBackPushRangedDurationIncreased when kind == AttackKind.Ranged:
                case BCardEffect.JumpBackPushMagicalDurationIncreased when kind == AttackKind.Magical:
                    hundredths += bCard.FirstData;
                    break;
            }
        }

        return milliseconds * percent / 100 + hundredths * HundredthMilliseconds;
    }

    // Type 72 subtype 3 and type 119 subtype 2.
    public int RangeBonus(IAliveEntity caster) =>
        buffService.GetActiveBuffs(caster).SelectMany(b => b.BCards).Sum(b => b.Effect() switch
        {
            BCardEffect.FearSkillAttackRangedIncreased => b.FirstData,
            BCardEffect.FearSkillAttackRangedDecreased => -b.FirstData,
            BCardEffect.HeatPointsAttackRangeByHeatPoints when caster is PlayerComponentBundle heated => HeatScale.Of(b, heated.GaugePoints),
            _ => 0,
        });

    // Type 65 subtype 1: an attack that strikes an area strikes a wider one.
    public short Area(IAliveEntity caster, SkillKind kind, short targetRange) =>
        kind == SkillKind.Attack && targetRange > 0
            ? (short)(targetRange + buffService.GetActiveBuffs(caster).SelectMany(b => b.BCards)
                .Where(b => b.Effect() == BCardEffect.FireCannoneerRangeBuffAoeIncreased).Sum(b => b.FirstData))
            : targetRange;

    // A player's cast time counts tenths of a second, that of a monster, an NPC or a NosMate fifths, and the blow
    // always lands one of them early: in the packet traces a player's cast time of 10 takes 0.9 s and a monster's 1.8 s.
    private static int BareCastTimeMs(IAliveEntity caster, int castTime) =>
        Math.Max(0, castTime - 1) * (caster is PlayerComponentBundle ? 100 : 200);

    private static int Percent(IAliveEntity caster, IReadOnlyList<BCardDto> held, BCardEffect increase, BCardEffect decrease) =>
        held.Sum(bCard => bCard.Effect() == increase ? BattleStatsProvider.ScaleByLevel(bCard, caster.Level)
            : bCard.Effect() == decrease ? -BattleStatsProvider.ScaleByLevel(bCard, caster.Level)
            : 0);
}
