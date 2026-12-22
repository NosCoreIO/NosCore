//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Pulse;

[HandlesBCard(BCardEffect.TeamArenaBuffRestoreMpPercent)]
public sealed class TeamArenaMpRestore : IBCardPulseEffect
{
    public static void Apply(in BCardPulseContext context)
        => context.Totals.MpGainFixed += context.Times
            * Math.Max((long)context.Totals.Bearer.MaxMp * context.Card.FirstData / 100, context.Card.SecondData);
}
