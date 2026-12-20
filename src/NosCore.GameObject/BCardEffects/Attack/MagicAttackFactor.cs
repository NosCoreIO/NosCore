//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.MultAttackMagicalAttackIncreased)]
[HandlesBCard(BCardEffect.MultAttackMagicalAttackDecreased, Reduces = true)]
public sealed class MagicAttackFactor : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.FactorAttackMagical += context.Value;
}
