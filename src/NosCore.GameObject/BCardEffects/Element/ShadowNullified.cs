//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Element;

// 42/51: the bearer's attacks lose the damage of the shadow element.
[HandlesBCard(BCardEffect.NoCharacteristicValueDarkElementNullified)]
public sealed class ShadowNullified : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.ShadowNullified = true;
}
