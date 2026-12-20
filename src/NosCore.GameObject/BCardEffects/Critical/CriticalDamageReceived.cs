//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Critical;

[HandlesBCard(BCardEffect.CriticalDamageFromCriticalIncreased)]
[HandlesBCard(BCardEffect.CriticalDamageFromCriticalDecreased, Reduces = true)]
public sealed class CriticalDamageReceived : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.CritReceived += context.Value;
}
