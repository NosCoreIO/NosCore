//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService;

// What the cards a caster holds make of a skill's cooldown and MP cost, whether a player, a NosMate or a monster casts.
public static class SkillCosts
{
    private const int MaximumCooldownDecrease = 80;

    // Clients are told a cooldown in tenths of a second, rounded up.
    public static int Cooldown(IAliveEntity caster, IReadOnlyList<BCardDto> held, int milliseconds, AttackKind kind)
    {
        var percent = Percent(caster, held, BCardEffect.MoraleSkillCooldownIncreased, BCardEffect.MoraleSkillCooldownDecreased);
        if (kind == AttackKind.Magical)
        {
            percent += Percent(caster, held, BCardEffect.AbsorbedSpiritMagicCooldownIncreased, BCardEffect.AbsorbedSpiritMagicCooldownDecreased);
        }

        var tenths = Math.Ceiling(milliseconds * (100 + Math.Max(-MaximumCooldownDecrease, percent)) / 10000d);
        return (int)tenths * 100;
    }

    public static int Mp(IAliveEntity caster, IReadOnlyList<BCardDto> held, int cost) =>
        cost * Math.Max(0, 100 + Percent(caster, held, BCardEffect.CastingManaForSkillsIncreased, BCardEffect.CastingManaForSkillsDecreased)) / 100;

    private static int Percent(IAliveEntity caster, IReadOnlyList<BCardDto> held, BCardEffect increase, BCardEffect decrease) =>
        held.Sum(bCard => bCard.Effect() == increase ? BattleStatsProvider.ScaleByLevel(bCard, caster.Level)
            : bCard.Effect() == decrease ? -BattleStatsProvider.ScaleByLevel(bCard, caster.Level)
            : 0);
}
