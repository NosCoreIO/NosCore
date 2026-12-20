//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Element;

// Type 96, "the equipped fairy's element": the fairy's rate is the character's
// element rate, so it lands there whatever element the fairy has.
[HandlesBCard(BCardEffect.IncreaseFairyElement)]
[HandlesBCard(BCardEffect.DecreaseFairyElement, Reduces = true)]
public sealed class FairyElement : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.FairyElement += context.Value;
}
