//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Critical;

// Type 118 subtypes 3 and 4: a skill's critical damage or chance rises by FirstData while its caster holds the
// card in SecondData.
[HandlesBCard(BCardEffect.ArmourPiercingCriticalDamageWhileActive)]
[HandlesBCard(BCardEffect.ArmourPiercingCriticalDamageWhileActiveReduced, Reduces = true)]
[HandlesBCard(BCardEffect.ArmourPiercingCriticalChanceWhileActive)]
[HandlesBCard(BCardEffect.ArmourPiercingCriticalChanceWhileActiveReduced, Reduces = true)]
public sealed class CriticalWhileCardActive : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context)
    {
        var cardId = context.Card.SecondData;
        if (context.Buffs.All(buff => buff.CardId != cardId))
        {
            return;
        }

        if (context.Card.Effect() is BCardEffect.ArmourPiercingCriticalDamageWhileActive
            or BCardEffect.ArmourPiercingCriticalDamageWhileActiveReduced)
        {
            context.Totals.CritDamage += context.Value;
        }
        else
        {
            context.Totals.CritInflicting += context.Value;
        }
    }
}
