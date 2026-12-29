//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.Time;
using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NodaTime;
using System;

namespace NosCore.GameObject.Ecs.Extensions;

public static class PlayerSpPointExtensions
{
    public static void AddSpPoints(this PlayerComponentBundle player, int spPointToAdd, IOptions<WorldConfiguration> worldConfiguration)
    {
        var newValue = player.SpPoint + spPointToAdd;
        player.SpPoint = newValue > worldConfiguration.Value.MaxSpPoints
            ? worldConfiguration.Value.MaxSpPoints : newValue;
    }

    // Basic points come back in full each day; additional points are never refilled.
    public static bool RefillSpPointsIfDue(this PlayerComponentBundle player, Instant now, IOptions<WorldConfiguration> worldConfiguration)
    {
        if (ServerCalendar.Local.DayOf(player.SpPointsRefilledAt) >= ServerCalendar.Local.DayOf(now))
        {
            return false;
        }

        player.SpPointsRefilledAt = now;
        if (player.SpPoint >= worldConfiguration.Value.MaxSpPoints)
        {
            return false;
        }

        player.SpPoint = worldConfiguration.Value.MaxSpPoints;
        return true;
    }

    public static int AddAdditionalSpPoints(this PlayerComponentBundle player, int spPointToAdd, IOptions<WorldConfiguration> worldConfiguration)
    {
        var before = player.SpAdditionPoint;
        var added = (int)Math.Clamp((long)worldConfiguration.Value.MaxAdditionalSpPoints - before, 0, Math.Max(0, spPointToAdd));
        player.SpAdditionPoint = before + added;
        return added;
    }
}
