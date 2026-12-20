//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Accuracy;

[HandlesBCard(BCardEffect.IncreaseDodgeByMissingHp)]
[HandlesBCard(BCardEffect.DecreaseDodgeByMissingHp, Reduces = true)]
public sealed class DodgeByMissingHp : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.DodgeByMissingHp += context.Value;
}
