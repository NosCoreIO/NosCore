//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Critical;

[HandlesBCard(BCardEffect.SpecialCriticalAlwaysReceives)]
public sealed class AlwaysReceiveCritical : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.CritReceivedOverride = CriticalOverride.Raise(context.Totals.CritReceivedOverride, 100);
}
