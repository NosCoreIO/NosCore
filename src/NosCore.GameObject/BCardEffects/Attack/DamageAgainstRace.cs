//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.SpecialisationBuffResistanceIncreaseDamageAgainst)]
[HandlesBCard(BCardEffect.SpecialisationBuffResistanceReduceDamageAgainst)]
public sealed class DamageAgainstRace : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context)
    {
        if (RaceAttack.FromBCard(context.Card) is { } raceAttack)
        {
            (context.Totals.RaceAttack ??= []).Add(raceAttack);
        }
    }
}
