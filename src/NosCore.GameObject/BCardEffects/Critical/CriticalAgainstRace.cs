//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.BCardEffects.Critical;

[HandlesBCard(BCardEffect.SpecialisationBuffResistanceIncreaseCriticalAgainst)]
[HandlesBCard(BCardEffect.SpecialisationBuffResistanceReduceCriticalAgainst, Reduces = true)]
public sealed class CriticalAgainstRace : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) =>
        (context.Totals.RaceCritical ??= []).Add(RaceAttack.FromCard(context.Card.FirstData, context.Signed(context.Card.SecondData)));
}
