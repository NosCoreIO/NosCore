//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Critical;

[HandlesBCard(BCardEffect.CriticalInflictingIncreased)]
[HandlesBCard(BCardEffect.CriticalInflictingReduced, Reduces = true)]
public sealed class CriticalChance : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.CritInflicting += context.Value;
}
