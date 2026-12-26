//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Arch.Core;
using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Services.BattleService;
using NosCore.Networking;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Ecs.Ticks;

[MapTick(220)]
public sealed class RespawnTick(ILogger<RespawnTick> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
    IRandomProvider random) : IMapTick
{
    private const int RoamingTries = 100;

    private readonly RespawnSystem _system = new();
    private readonly List<Entity> _due = new();

    public async Task TickAsync(MapInstance map, Instant now)
    {
        var world = map.EcsWorld;
        _due.Clear();
        _system.TakeDue(world, now, _due);
        foreach (var entity in _due)
        {
            var visualType = world.TryGetComponent<EntityIdentityComponent>(entity)?.VisualType;
            try
            {
                if (visualType == VisualType.Monster)
                {
                    var monster = new MonsterComponentBundle(entity, world);
                    // Only a walker scatters; one that never moves always comes back on the same cell.
                    monster.Respawn(monster is { IsMoving: true, NpcMonster.Speed: > 0 }
                        ? map.Map.RespawnCell(monster.FirstX, monster.FirstY, random)
                        : (monster.FirstX, monster.FirstY));
                    await map.SendPacketAsync(monster.GenerateIn());
                }
                else if (visualType == VisualType.Npc)
                {
                    var npc = new NpcComponentBundle(entity, world);
                    if (npc.RespawnsAnywhere && map.Map.RandomWalkableCell(random, RoamingTries) is { } cell)
                    {
                        // It walks around where it came back, not where it used to be.
                        npc.FirstX = cell.X;
                        npc.FirstY = cell.Y;
                    }

                    npc.Respawn();
                    await map.SendPacketsAsync([npc.GenerateCancelTarget(), npc.GenerateIn()]);
                }
            }
            catch (Exception e)
            {
                logger.LogError(e, logLanguage[LogLanguageKey.RESPAWN_LIFE_TICK_FAILED], entity, map.Map.MapId);
            }
        }
    }
}
