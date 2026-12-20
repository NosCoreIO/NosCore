//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Location;

[HandlesBCard(BCardEffect.GlacernonPvpAttackIncreased)]
[HandlesBCard(BCardEffect.GlacernonPvpAttackReduced, Reduces = true)]
[HandlesBCard(BCardEffect.GlacernonPvpDamageIncreased)]
public sealed class GlacernonPvpAttack : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context)
    {
        if (context.Map?.IsAct4 == true)
        {
            context.Totals.PvpAttack += context.First;
        }
    }
}
