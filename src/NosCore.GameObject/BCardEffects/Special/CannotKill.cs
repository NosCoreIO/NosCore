//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Special;

[HandlesBCard(BCardEffect.NoDefeatAndNoDamageDecreaseHpNoKill)]
public sealed class CannotKill : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.CannotKill = true;
}
