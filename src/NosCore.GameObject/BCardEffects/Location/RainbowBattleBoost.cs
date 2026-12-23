//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Map;

namespace NosCore.GameObject.BCardEffects.Location;

// Counts only in a Rainbow Battle: FirstData on PvP attack, SecondData on movement speed.
[HandlesBCard(BCardEffect.RainbowBattleDamageAndSpeedBoost)]
[HandlesBCard(BCardEffect.RainbowBattleDamageAndSpeedReduced, Reduces = true)]
public sealed class RainbowBattleBoost : IBCardStatEffect, IBCardSpeedEffect
{
    public static void Apply(in BCardStatContext context)
    {
        if (context.Map?.MapInstanceType == MapInstanceType.RainbowBattleInstance)
        {
            context.Totals.PvpAttack += context.First;
        }
    }

    public static void Apply(in BCardLineContext<SpeedTotals> context) =>
        context.Totals.Bonus += context.Totals.InRainbowBattle ? context.Second : 0;
}
