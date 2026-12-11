//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService;

// The armour prevents damage until it has taken its whole amount, then breaks.
public sealed class MagicArmourService(IBuffService buffService, IClock clock) : IMagicArmourService
{
    public async Task<int> AbsorbAsync(IAliveEntity target, int damage)
    {
        var buffs = target.BuffState();
        if (buffs == null || damage <= 0)
        {
            return damage;
        }

        var now = clock.GetCurrentInstant();
        foreach (var (cardId, buff) in buffs)
        {
            var left = buff.BCards.Where(b => b.Effect() == BCardEffect.MagicArmourFlat).Sum(b => b.FirstData)
                - buff.ArmourDamagePrevented;
            if (buff.ExpiresAt <= now || left <= 0)
            {
                continue;
            }

            var prevented = Math.Min(left, damage);
            if (!buffs.TryUpdate(cardId, buff with { ArmourDamagePrevented = buff.ArmourDamagePrevented + prevented }, buff))
            {
                continue;
            }

            if (prevented == left)
            {
                await buffService.RemoveAsync(target, cardId);
            }

            damage -= prevented;
            if (damage == 0)
            {
                break;
            }
        }

        return damage;
    }
}
