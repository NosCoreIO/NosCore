//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.BCardEffects.Chance;

// Type 90 does not say whose hits it means. Only a fire monster carries it, and its counterpart of water carries type 98.
[HandlesBCard(BCardEffect.FireAttackDamageIncreasedChance)]
[HandlesBCard(BCardEffect.FireAttackDamageReducedChance, Reduces = true)]
[HandlesBCard(BCardEffect.FireDamageIncreasedChance)]
[HandlesBCard(BCardEffect.FireDamageReducedChance, Reduces = true)]
public sealed class FireElementalDamageTakenChance : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        (context.Totals.ElementalDamageTaken ??= []).Add(new ElementalDamageTaken(context.Card.FirstData, context.Second, 1));
}
