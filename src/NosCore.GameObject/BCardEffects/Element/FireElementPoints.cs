//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Element;

[HandlesBCard(BCardEffect.ElementFireIncreased)]
[HandlesBCard(BCardEffect.ElementFireDecreased, Reduces = true)]
[HandlesBCard(BCardEffect.IncreaseDamageFireIncreased)]
[HandlesBCard(BCardEffect.IncreaseDamageFireDecreased, Reduces = true)]
public sealed class FireElementPoints : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.ElementFire += context.Value;
}
