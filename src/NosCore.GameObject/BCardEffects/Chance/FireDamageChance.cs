//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.BCardEffects.Chance;

[HandlesBCard(BCardEffect.FireAttackDamageIncreasedChance)]
[HandlesBCard(BCardEffect.FireAttackDamageReducedChance, Reduces = true)]
[HandlesBCard(BCardEffect.FireDamageIncreasedChance)]
[HandlesBCard(BCardEffect.FireDamageReducedChance, Reduces = true)]
public sealed class FireDamageChance : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        (context.Totals.ChanceDamage ??= []).Add(new ChanceDamage(context.Card.FirstData, context.Second, ChanceDamageScope.ElementalHit, 1));
}
