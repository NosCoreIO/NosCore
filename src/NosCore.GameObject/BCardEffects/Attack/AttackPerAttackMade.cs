//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.AttackPerStack)]
public sealed class AttackPerAttackMade : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        context.Totals.DamageAll += context.First * Math.Min(context.Buff?.AttacksMade ?? 0, context.Card.SecondData);
}
