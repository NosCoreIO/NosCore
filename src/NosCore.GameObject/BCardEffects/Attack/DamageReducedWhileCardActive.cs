//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.DamageReducedWhileBuffActive, Reduces = true)]
public sealed class DamageReducedWhileCardActive : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context)
    {
        var cardId = context.Card.SecondData;
        if (context.Buffs.Any(buff => buff.CardId == cardId))
        {
            context.Totals.DamageDealt += context.First;
        }
    }
}
