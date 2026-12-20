//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Attack;

// Types 34 and 35 state a factor, not a percentage: "attack power is
// multiplied by %s". The values are small whole numbers, so folding them into
// the percentage totals would turn a fivefold armour into a five per cent one.
// The decreasing half divides.
[HandlesBCard(BCardEffect.MultAttackAllAttackIncreased)]
[HandlesBCard(BCardEffect.MultAttackAllAttackDecreased, Reduces = true)]
public sealed class AllAttackFactor : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.FactorAttackAll += context.Value;
}
