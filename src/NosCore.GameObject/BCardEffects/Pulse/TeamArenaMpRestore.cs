//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.BCardEffects.Pulse;

[HandlesBCard(BCardEffect.TeamArenaBuffRestoreMpPercent)]
public sealed class TeamArenaMpRestore : IBCardPulseEffect
{
    public static void Apply(in BCardPulseContext context)
        => context.Totals.MpGainFixed += context.Times * Amount(context.Card, context.Totals.Bearer);

    public static long Amount(BCardDto card, IAliveEntity bearer) => Math.Max((long)bearer.MaxMp * card.FirstData / 100, card.SecondData);
}
