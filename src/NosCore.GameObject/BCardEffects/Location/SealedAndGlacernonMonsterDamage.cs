//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Location;

// 90/41: the first value counts against monsters released from a Sealed Vessel, wherever they are,
// the second against every monster in Glacernon.
[HandlesBCard(BCardEffect.IncreaseDamageVsSealedAndGlacernonMonsters)]
public sealed class SealedAndGlacernonMonsterDamage : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context)
    {
        context.Totals.MonsterDamage += context.Map?.IsAct4 == true ? context.Card.SecondData : 0;
        context.Totals.SealedVesselDamage += context.Card.FirstData;
    }
}
