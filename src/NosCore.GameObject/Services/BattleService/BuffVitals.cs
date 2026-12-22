//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Services.BattleService;

// What the cards a bearer holds do to HP and MP outside the regular pulse: once as they land, on each
// cast, and to a killer.
public sealed class BuffVitals(IBuffService buffService)
{
    private static int Held(int current, int next, bool noLoss, bool noGain) =>
        next < current && noLoss || next > current && noGain ? current : next;

    // Type 57 subtype 42 holds both bars the way the Time Circle's two cards hold one each.
    public bool BlocksHpRecovery(IAliveEntity target) =>
        buffService.HasEffect(target, BCardEffect.TimeCircleSkillsDisableHpRecovery) || buffService.HasEffect(target, BCardEffect.SummonedMonsterAttackNoHpMpRecovery);

    public bool BlocksMpRecovery(IAliveEntity target) =>
        buffService.HasEffect(target, BCardEffect.TimeCircleSkillsDisableMpRecovery) || buffService.HasEffect(target, BCardEffect.SummonedMonsterAttackNoHpMpRecovery);

    public async Task GiveAsync(IAliveEntity entity, int hp, int mp)
    {
        if (!entity.IsAlive)
        {
            return;
        }

        var newHp = Held(entity.Hp, Math.Min(entity.MaxHp, entity.Hp + hp),
            buffService.KeepsHp(entity), BlocksHpRecovery(entity));
        var newMp = Held(entity.Mp, Math.Min(entity.MaxMp, entity.Mp + mp),
            buffService.KeepsMp(entity), BlocksMpRecovery(entity));
        var hpChange = newHp - entity.Hp;
        if (hpChange == 0 && newMp == entity.Mp)
        {
            return;
        }

        entity.Hp = newHp;
        entity.Mp = newMp;
        await entity.ShowVitalsAsync(hpChange);
    }

    // Type 131 subtype 31: as the card runs out its bearer loses a share of the damage it took meanwhile,
    // up to SecondData percent of its maximum HP. Like periodic damage it never takes the last hit point.
    public async Task TakeStoredDamageAsync(IAliveEntity bearer, BuffInstance buff)
    {
        var loss = buff.BCards.Where(b => b.Effect() == BCardEffect.StoredDamageTakenAppliedOnExpiry)
            .Sum(b => Math.Min(buff.DamageTaken * b.FirstData / 100, (long)bearer.MaxHp * b.SecondData / 100));
        if (loss > 0)
        {
            await GiveAsync(bearer, -(int)Math.Min(loss, bearer.Hp - 1), 0);
        }
    }

    // Only an entity on the bearer's map is changed from the pulse: that map's executor is the one running.
    public static bool IsOn(IAliveEntity entity, MapInstance map) => entity switch
    {
        PlayerComponentBundle { At: var (playerEntity, world) } => world == map.EcsWorld && world.IsAlive(playerEntity),
        MonsterComponentBundle m => m.World == map.EcsWorld && map.EcsWorld.IsAlive(m.Entity),
        NpcComponentBundle n => n.World == map.EcsWorld && map.EcsWorld.IsAlive(n.Entity),
        MateComponentBundle mate => mate.World == map.EcsWorld && map.EcsWorld.IsAlive(mate.Entity),
        _ => false,
    };

    public Task ApplyCastingEffectsAsync(IAliveEntity caster, int mpSpent = 0, bool attackSkill = false) => caster.OnMapAsync(async () =>
    {
        long loss = 0;
        foreach (var buff in buffService.GetActiveBuffs(caster))
        {
            foreach (var bCard in buff.BCards)
            {
                if (bCard.Effect() == BCardEffect.HealingBurningAndCastingDecreaseHpWhenCasting)
                {
                    loss += BattleStatsProvider.ScaleByLevel(bCard, buff.CasterLevel ?? caster.Level);
                }
                else if (bCard.Effect() == BCardEffect.HealingBurningAndCastingHpDecreasedByConsumingMp)
                {
                    loss += (long)mpSpent * bCard.FirstData / 100;
                }
                else if (attackSkill && bCard.Effect() == BCardEffect.FourthGlacernonFamilyRaidHpCostOnAttackSkill)
                {
                    loss += (long)caster.Hp * bCard.FirstData / 100;
                }
            }
        }

        if (loss == 0 || !caster.IsAlive || buffService.KeepsHp(caster))
        {
            return;
        }

        var hp = (int)Math.Max(Math.Min(1, caster.Hp), caster.Hp - loss);
        var hpChange = hp - caster.Hp;
        if (hpChange == 0)
        {
            return;
        }

        caster.Hp = hp;
        await caster.ShowVitalsAsync(hpChange);
    });

    public Task ApplyOnceAsync(IAliveEntity target, IReadOnlyList<BCardDto> bCards) => target.OnMapAsync(async () =>
    {
        if (!target.IsAlive)
        {
            return;
        }

        var totals = new VitalTotals();
        foreach (var bCard in bCards)
        {
            if (BCardVitals.TryGet(bCard.Effect(), out var vital))
            {
                totals.Add(vital, vital.AmountOnce(bCard, target, null));
            }
        }

        var hpChange = totals.HpGain - totals.HpLoss;
        var mpChange = totals.MpGain - totals.MpLoss;
        var hp = (int)Math.Clamp(target.Hp + hpChange, Math.Min(1, target.Hp), target.MaxHp);
        var mp = (int)Math.Clamp(target.Mp + mpChange, 0, target.MaxMp);
        if (hp == target.Hp && mp == target.Mp)
        {
            return;
        }

        var shownHpChange = hp - target.Hp;
        target.Hp = hp;
        target.Mp = mp;
        await target.ShowVitalsAsync(shownHpChange);
    });

    public async Task ApplyKillerHpCardsAsync(IAliveEntity victim, IAliveEntity killer)
    {
        var percent = buffService.GetActiveBuffs(victim).SelectMany(b => b.BCards).Sum(b => b.Effect() switch
        {
            BCardEffect.SniperAttackKillerHpIncreasing => b.FirstData,
            BCardEffect.SniperAttackKillerHpReducing => -b.FirstData,
            _ => 0,
        });
        if (percent == 0 || !killer.IsAlive)
        {
            return;
        }

        var missing = Math.Max(0, killer.MaxHp - killer.Hp);
        var hp = (int)Math.Clamp(killer.Hp + (long)missing * percent / 100, 1, killer.MaxHp);
        var hpChange = hp - killer.Hp;
        if (hpChange == 0)
        {
            return;
        }

        killer.Hp = hp;
        await killer.ShowVitalsAsync(hpChange);
    }
}
