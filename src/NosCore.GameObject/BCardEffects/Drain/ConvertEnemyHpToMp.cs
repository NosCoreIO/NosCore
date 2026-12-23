//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Drain;

[HandlesBCard(BCardEffect.DrainAndStealConvertEnemyHptoMp)]
public sealed class ConvertEnemyHpToMp : IBCardDrainEffect
{
    public static void Apply(in BCardLineContext<DrainTotals> context)
    {
        var (attacker, target) = (context.Totals.Attacker, context.Totals.Target);
        var converted = Math.Max(0, Math.Min(context.Value, target.Hp - 1));
        target.Hp -= converted;
        attacker.Mp = Math.Min(attacker.MaxMp, attacker.Mp + converted);
    }
}
