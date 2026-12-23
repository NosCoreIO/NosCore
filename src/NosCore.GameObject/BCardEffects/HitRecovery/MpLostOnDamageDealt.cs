//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.HitRecovery;

[HandlesBCard(BCardEffect.ReflectionMpDecreased)]
public sealed class MpLostOnDamageDealt : IBCardDamageDealtEffect
{
    public static void Apply(in BCardLineContext<HitRecoveryTotals> context)
        => context.Totals.MpLossPercent += context.Value;
}
