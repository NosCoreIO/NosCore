//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Element;

// Fairy element raised while the card SecondData names is on the holder.
[HandlesBCard(BCardEffect.AbsorbedSpiritFairyElementWhenActive)]
public sealed class FairyElementWhileCardActive : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context)
    {
        var card = context.Card.SecondData;
        if (context.Buffs.Any(buff => buff.CardId == card))
        {
            context.Totals.FairyElement += context.Card.FirstData;
        }
    }
}
