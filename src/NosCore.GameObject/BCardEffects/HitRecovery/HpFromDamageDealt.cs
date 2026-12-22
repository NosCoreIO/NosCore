//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.HitRecovery;

[HandlesBCard(BCardEffect.ReflectionHpIncreased)]
public sealed class HpFromDamageDealt : IBCardDamageDealtEffect
{
    public static void Apply(in BCardLineContext<HitRecoveryTotals> context)
        => context.Totals.HpPercent += context.Value;
}
