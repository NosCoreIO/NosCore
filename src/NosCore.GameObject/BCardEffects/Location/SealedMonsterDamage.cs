//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Map;

namespace NosCore.GameObject.BCardEffects.Location;

// 90/21: the first value counts against monsters released from a Sealed Vessel, wherever they are,
// the second against every monster in the Land of Death. 101/21 only has the first.
[HandlesBCard(BCardEffect.IncreaseDamageVsSealed)]
[HandlesBCard(BCardEffect.IncreaseDamageToSealed)]
public sealed class SealedMonsterDamage : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context)
    {
        context.Totals.MonsterDamage += context.Map?.MapInstanceType == MapInstanceType.LodInstance ? context.Card.SecondData : 0;
        context.Totals.SealedVesselDamage += context.Card.FirstData;
    }
}
