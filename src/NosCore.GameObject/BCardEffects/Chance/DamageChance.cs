//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.BCardEffects.Chance;

[HandlesBCard(BCardEffect.CriticalDamageIncreasingPropability)]
[HandlesBCard(BCardEffect.CriticalDamageReducingPropability, Reduces = true)]
[HandlesBCard(BCardEffect.IncreaseDamageIncreasingPropability)]
[HandlesBCard(BCardEffect.IncreaseDamageDecreasingPropability, Reduces = true)]
[HandlesBCard(BCardEffect.LionLoaDamageChance)]
[HandlesBCard(BCardEffect.EagleLoaDamageChance)]
[HandlesBCard(BCardEffect.SnakeLoaDamageChance)]
[HandlesBCard(BCardEffect.BearLoaDamageChance)]
public sealed class DamageChance : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        (context.Totals.ChanceDamage ??= []).Add(new ChanceDamage(context.Card.FirstData, context.Second, ChanceDamageScope.AnyHit, 0));
}
