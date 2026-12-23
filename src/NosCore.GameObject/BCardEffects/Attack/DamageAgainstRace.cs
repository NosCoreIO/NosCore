//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.SpecialisationBuffResistanceIncreaseDamageAgainst)]
[HandlesBCard(BCardEffect.SpecialisationBuffResistanceReduceDamageAgainst, Reduces = true)]
public sealed class DamageAgainstRace : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) =>
        (context.Totals.RaceAttack ??= []).Add(RaceAttack.FromCard(context.Card.FirstData, context.Signed(context.Card.SecondData)));
}
