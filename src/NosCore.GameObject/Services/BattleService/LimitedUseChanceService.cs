//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService;

// Cards whose first value is a chance and whose second value caps how many times it can land.
public sealed class LimitedUseChanceService(IRandomProvider random, IClock clock) : ILimitedUseChanceService
{
    public bool TryDodge(IAliveEntity bearer) =>
        TrySpend(bearer, BCardEffect.DodgeChanceLimitedUses, b => b.LimitedDodgesSpent,
            b => b with { LimitedDodgesSpent = b.LimitedDodgesSpent + 1 });

    public bool TryGuaranteeHit(IAliveEntity bearer) =>
        TrySpend(bearer, BCardEffect.NextAttackHitsChanceLimitedUses, b => b.LimitedHitsSpent,
            b => b with { LimitedHitsSpent = b.LimitedHitsSpent + 1 });

    public void CountCriticalHit(IAliveEntity bearer)
    {
        var buffs = bearer.BuffState();
        if (buffs == null)
        {
            return;
        }

        var now = clock.GetCurrentInstant();
        foreach (var (cardId, buff) in buffs)
        {
            var cap = buff.BCards.Where(b => b.Effect() == BCardEffect.IncreaseCritDamageWithCount)
                .Select(b => b.SecondData).DefaultIfEmpty(0).Max();
            if (buff.ExpiresAt > now && buff.CriticalHitsLanded < cap)
            {
                buffs.TryUpdate(cardId, buff with { CriticalHitsLanded = buff.CriticalHitsLanded + 1 }, buff);
            }
        }
    }

    private bool TrySpend(IAliveEntity bearer, BCardEffect effect, Func<BuffInstance, int> spent,
        Func<BuffInstance, BuffInstance> spend)
    {
        var buffs = bearer.BuffState();
        if (buffs == null)
        {
            return false;
        }

        var now = clock.GetCurrentInstant();
        foreach (var (cardId, buff) in buffs)
        {
            if (buff.ExpiresAt <= now)
            {
                continue;
            }

            foreach (var card in buff.BCards.Where(b => b.Effect() == effect))
            {
                if (spent(buff) < card.SecondData && random.Next(0, 100) < card.FirstData
                    && buffs.TryUpdate(cardId, spend(buff), buff))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
