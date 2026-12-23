//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Element;

[HandlesBCard(BCardEffect.ElementDarkIncreased)]
[HandlesBCard(BCardEffect.ElementDarkDecreased, Reduces = true)]
[HandlesBCard(BCardEffect.IncreaseDamageDarkIncreased)]
[HandlesBCard(BCardEffect.IncreaseDamageDarkDecreased, Reduces = true)]
public sealed class ShadowElementPoints : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.ElementDark += context.Value;
}
