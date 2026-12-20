//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.BCardEffects.Element;

[HandlesBCard(BCardEffect.IncreaseFairyElementOnAttack)]
[HandlesBCard(BCardEffect.DecreaseFairyElementOnAttack, Reduces = true)]
public sealed class FairyElementChanceOnAttack : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        (context.Totals.FairyElementChance ??= []).Add(new ChanceDamage(context.Card.FirstData, context.Second));
}
