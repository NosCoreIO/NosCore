//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Pulse;

[HandlesBCard(BCardEffect.TeamArenaBuffRestoreHpPercent)]
public sealed class TeamArenaHpRestore : IBCardPulseEffect
{
    public static void Apply(in BCardPulseContext context)
        => context.Totals.HpGainFixed += context.Times
            * Math.Max((long)context.Totals.Bearer.MaxHp * context.Card.FirstData / 100, context.Card.SecondData);
}
