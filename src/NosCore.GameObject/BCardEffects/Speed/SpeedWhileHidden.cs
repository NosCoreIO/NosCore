//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Speed;

[HandlesBCard(BCardEffect.MoveSpeedWhileHiddenIncreased)]
[HandlesBCard(BCardEffect.MoveSpeedWhileHiddenDecreased, Reduces = true)]
public sealed class SpeedWhileHidden : IBCardSpeedEffect
{
    public static void Apply(in BCardLineContext<SpeedTotals> context) =>
        context.Totals.Bonus += context.Totals.Hidden ? context.First : 0;
}
