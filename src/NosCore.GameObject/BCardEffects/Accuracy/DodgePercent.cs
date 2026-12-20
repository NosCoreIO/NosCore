//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Accuracy;

[HandlesBCard(BCardEffect.IncreaseDodge)]
[HandlesBCard(BCardEffect.DecreaseDodge, Reduces = true)]
[HandlesBCard(BCardEffect.DodgeIncreasedPercent)]
public sealed class DodgePercent : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.DodgePercent += context.Value;
}
