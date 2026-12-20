//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.TeamArenaBuffSecondBasicAttackChance)]
public sealed class SecondBasicAttack : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context)
    {
        context.Totals.SecondBasicAttackChance += context.Card.FirstData;
        context.Totals.SecondBasicAttackPercent = Math.Max(context.Totals.SecondBasicAttackPercent, context.Card.SecondData);
    }
}
