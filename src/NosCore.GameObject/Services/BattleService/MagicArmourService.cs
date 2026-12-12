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
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService;

// The armour prevents damage until it has taken its whole amount, then breaks: a flat amount
// for 107/11, a percentage of the bearer's maximum HP for 12/51.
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
            var left = Pool(buff, target.MaxHp) - buff.ArmourDamagePrevented;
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

    private static int Pool(BuffInstance buff, int maxHp) =>
        buff.BCards.Sum(b => b.Effect() switch
        {
            BCardEffect.MagicArmourFlat => b.FirstData,
            BCardEffect.AbsorptionMaxHpAsDamage => (int)((long)maxHp * b.FirstData / 100),
            _ => 0,
        });
}
