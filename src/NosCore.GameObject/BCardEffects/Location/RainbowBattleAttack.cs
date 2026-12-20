//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Map;

namespace NosCore.GameObject.BCardEffects.Location;

[HandlesBCard(BCardEffect.RainbowBattleDamageAndSpeedBoost)]
[HandlesBCard(BCardEffect.RainbowBattleDamageAndSpeedReduced, Reduces = true)]
public sealed class RainbowBattleAttack : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context)
    {
        if (context.Map?.MapInstanceType == MapInstanceType.RainbowBattleInstance)
        {
            context.Totals.PvpAttack += context.First;
        }
    }
}
