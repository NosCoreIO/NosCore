//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService;

// Type 91 subtype 5 on a card marks its bearer: the next blow from whoever placed it lands harder and takes the card off.
public static class EnemyMark
{
    public static async Task<int> SpendAsync(IBuffService buffService, IAliveEntity attacker, IAliveEntity target, int damage)
    {
        if (damage <= 0 || !buffService.HasEffect(target, BCardEffect.IncreaseDamageToMarkedEnemy)
            || buffService.GetActiveBuffs(target).FirstOrDefault(buff => IsFrom(attacker, buff.Caster)
                && buff.BCards.Any(card => card.Effect() == BCardEffect.IncreaseDamageToMarkedEnemy)) is not { } mark)
        {
            return damage;
        }

        var percent = mark.BCards.Where(card => card.Effect() == BCardEffect.IncreaseDamageToMarkedEnemy).Sum(card => card.FirstData);
        await buffService.RemoveAsync(target, mark.CardId);
        return (int)((long)damage * (100 + percent) / 100);
    }

    private static bool IsFrom(IAliveEntity attacker, IAliveEntity? caster) =>
        caster != null && attacker.MapInstance is { } map && BuffVitals.IsOn(caster, map)
        && caster.VisualType == attacker.VisualType && caster.VisualId == attacker.VisualId;
}
