//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.LordHatusDamageCap)]
public sealed class DamageCap : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        context.Totals.DamageCap = Math.Min(context.Totals.DamageCap ?? int.MaxValue, context.First);
}
