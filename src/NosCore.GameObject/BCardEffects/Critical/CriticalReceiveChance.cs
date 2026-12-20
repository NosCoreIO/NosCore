//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Critical;

[HandlesBCard(BCardEffect.SpecialCriticalReceivingChancePercent)]
public sealed class CriticalReceiveChance : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.CritReceivedOverride = CriticalOverride.Raise(context.Totals.CritReceivedOverride, context.Value);
}
