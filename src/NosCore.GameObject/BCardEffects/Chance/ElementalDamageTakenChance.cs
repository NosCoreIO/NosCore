//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.BCardEffects.Chance;

[HandlesBCard(BCardEffect.AllElementalDamageIncreasedChance)]
[HandlesBCard(BCardEffect.AllElementalDamageReducedChance, Reduces = true)]
public sealed class ElementalDamageTakenChance : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        (context.Totals.ElementalDamageTaken ??= []).Add(new ElementalDamageTaken(context.Card.FirstData, context.Second, null));
}
