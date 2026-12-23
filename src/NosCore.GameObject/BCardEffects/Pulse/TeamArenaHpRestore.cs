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

[HandlesBCard(BCardEffect.TeamArenaBuffRestoreHpPercent)]
public sealed class TeamArenaHpRestore : IBCardPulseEffect
{
    public static void Apply(in BCardPulseContext context)
        => context.Totals.HpGainFixed += context.Times * Amount(context.Card, context.Totals.Bearer);

    public static long Amount(BCardDto card, IAliveEntity bearer) => Math.Max((long)(bearer.MaxHp / 100) * card.FirstData, card.SecondData);
}
