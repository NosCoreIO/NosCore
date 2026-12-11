//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.PathFinder.Interfaces;

namespace NosCore.GameObject.Ecs.Ticks;

[MapTick(120)]
public sealed class EntityLifeTick(IMonsterAi monsterAi, IHeuristic distanceCalculator, IClock clock, IRandomProvider random) : IMapTick
{
    public async Task TickAsync(MapInstance map, Instant now)
    {
        foreach (var monster in map.EnumerateMonsters())
        {
            try
            {
                await monster.TickLifeAsync(monsterAi, distanceCalculator, clock, random);
            }
            catch (Exception e)
            {
                map.LogEntityFailure(e, "monster", monster.VisualId);
            }
        }

        foreach (var npc in map.EnumerateNpcs())
        {
            try
            {
                await npc.TickLifeAsync(monsterAi, distanceCalculator, clock, random);
            }
            catch (Exception e)
            {
                map.LogEntityFailure(e, "npc", npc.VisualId);
            }
        }
    }
}
