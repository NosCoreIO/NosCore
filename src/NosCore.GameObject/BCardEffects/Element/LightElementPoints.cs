//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Element;

[HandlesBCard(BCardEffect.ElementLightIncreased)]
[HandlesBCard(BCardEffect.ElementLightDecreased, Reduces = true)]
[HandlesBCard(BCardEffect.IncreaseDamageLightIncreased)]
[HandlesBCard(BCardEffect.IncreaseDamageLightDecreased, Reduces = true)]
public sealed class LightElementPoints : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.ElementLight += context.Value;
}
