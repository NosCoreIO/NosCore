//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Services.BattleService;

public interface IManaDrainService
{
    // Monsters flagged to lose their mana over time (Weak Skulls, eggs, pots) lose some every second;
    // one that runs dry kills itself and its 38/11 summon takes its place.
    Task TickAsync(MapInstance map, Instant now);
}

public sealed class ManaDrainService(IBuffService buffService, IGameEventDispatcher gameEvents, ISummonService summons)
    : IManaDrainService, ISingletonService
{
    // Fitted to the traces: Weak Skulls with 101 and 105 MP die by their own hand 20.5 and 21 s after
    // they appear at the earliest.
    public const int ManaPerSecond = 5;

    private static readonly Duration Interval = Duration.FromSeconds(1);

    public async Task TickAsync(MapInstance map, Instant now)
    {
        List<MonsterComponentBundle>? emptied = null;
        foreach (var monster in map.EnumerateMonsters())
        {
            if (!monster.IsAlive || monster.NpcMonster is not { DisappearAfterSecondsMana: true })
            {
                continue;
            }

            if (monster.LastRegen == Instant.MinValue || monster.LastRegen > now)
            {
                monster.LastRegen = now;
                continue;
            }

            if (now - monster.LastRegen < Interval)
            {
                continue;
            }

            monster.LastRegen = now;
            monster.Mp = Math.Max(0, monster.Mp - ManaPerSecond);
            if (monster.Mp == 0)
            {
                (emptied ??= new()).Add(monster);
            }
        }

        foreach (var monster in emptied ?? [])
        {
            await monster.DieByOwnHandAsync(buffService, gameEvents);
            await summons.SummonOutOfMpAsync(monster);
        }
    }
}
