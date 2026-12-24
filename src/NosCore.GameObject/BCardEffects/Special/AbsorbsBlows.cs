//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Special;

[HandlesBCard(BCardEffect.NoDefeatAndNoDamageTransferAttackPower)]
public sealed class AbsorbsBlows : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.AbsorbsBlows = true;
}
