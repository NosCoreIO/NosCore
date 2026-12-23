//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NodaTime;

namespace NosCore.GameObject.Ecs.Extensions;

public static class PlayerSpPointExtensions
{
    public static void AddSpPoints(this PlayerComponentBundle player, int spPointToAdd, IOptions<WorldConfiguration> worldConfiguration)
    {
        var newValue = player.SpPoint + spPointToAdd;
        player.SpPoint = newValue > worldConfiguration.Value.MaxSpPoints
            ? worldConfiguration.Value.MaxSpPoints : newValue;
    }

    // Basic points come back in full each UTC day; additional points are never refilled.
    public static bool RefillSpPointsIfDue(this PlayerComponentBundle player, Instant now, IOptions<WorldConfiguration> worldConfiguration)
    {
        if (player.SpPointsRefilledAt.InUtc().Date >= now.InUtc().Date)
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

    public static void AddAdditionalSpPoints(this PlayerComponentBundle player, int spPointToAdd, IOptions<WorldConfiguration> worldConfiguration)
    {
        var newValue = player.SpAdditionPoint + spPointToAdd;
        player.SpAdditionPoint = newValue > worldConfiguration.Value.MaxAdditionalSpPoints
            ? worldConfiguration.Value.MaxAdditionalSpPoints : newValue;
    }
}
