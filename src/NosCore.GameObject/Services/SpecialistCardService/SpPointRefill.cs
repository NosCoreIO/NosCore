//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using Microsoft.Extensions.Options;
using NodaTime;
using NosCore.Core.Configuration;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.SpecialistCardService;

// Basic specialist points are topped up once per UTC day; additional points are left as they are.
public static class SpPointRefill
{
    public static bool RefillSpPointsIfDue(this PlayerComponentBundle player, Instant now,
        IOptions<WorldConfiguration> worldConfiguration)
    {
        var character = player.CharacterDto;
        if (character.SpPointRefilledAt.InUtc().Date >= now.InUtc().Date)
        {
            return false;
        }

        character.SpPointRefilledAt = now;
        player.SpPoint = Math.Max(player.SpPoint, worldConfiguration.Value.MaxSpPoints);
        return true;
    }
}
