//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService.DamageSteps;

internal static class ChanceRolls
{
    // The sum of the percentages whose chance rolled, kept within [min, max].
    public static int RollPercent(this IRandomProvider random, IReadOnlyList<ChanceDamage>? effects, int min, int max)
    {
        var percent = 0;
        foreach (var effect in effects ?? [])
        {
            if (random.NextDouble() * 100 < effect.Chance)
            {
                percent += effect.Percent;
            }
        }

        return Math.Clamp(percent, min, max);
    }

    // Any landed blow under 5 does 1 to 5 instead.
    public static long AtLeastAScratch(this IRandomProvider random, long damage) => damage < 5 ? random.Next(1, 6) : damage;
}
