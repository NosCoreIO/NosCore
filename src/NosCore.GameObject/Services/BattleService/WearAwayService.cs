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

public interface IWearAwayService
{
    // Monsters flagged to lose their mana (Weak Skulls, eggs, pots) or their HP (miniatures, summoned heroes) over
    // time lose some every second; one with none left kills itself, and its 38/11 summon takes its place when it
    // was the mana that ran out. An NPC on a timer that comes back anywhere wears away the same way.
    Task TickAsync(MapInstance map, Instant now);
}

public sealed class WearAwayService(IBuffService buffService, IGameEventDispatcher gameEvents, ISummonService summons)
    : IWearAwayService, ISingletonService
{
    // Fitted to the traces: Weak Skulls with 101 and 105 MP die by their own hand 20.5 and 21 s after
    // they appear at the earliest.
    public const int ManaPerSecond = 5;

    // A miniature with 250 HP lasts 50 s and a hero with 10 HP lasts 2 s.
    public const int HpPerSecond = 5;

    private static readonly Duration Interval = Duration.FromSeconds(1);

    public async Task TickAsync(MapInstance map, Instant now)
    {
        List<MonsterComponentBundle>? emptied = null;
        List<MonsterComponentBundle>? wornOut = null;
        foreach (var monster in map.EnumerateMonsters())
        {
            if (!monster.IsAlive || monster.NpcMonster is not { } kind || !(kind.DisappearAfterSecondsMana || kind.LosesHpOverTime))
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

            // Stepping by the interval keeps a one second rhythm whatever the length of a map tick.
            monster.LastRegen = now - monster.LastRegen < Interval * 2 ? monster.LastRegen + Interval : now;
            if (kind.LosesHpOverTime)
            {
                if (monster.Hp <= HpPerSecond)
                {
                    (wornOut ??= new()).Add(monster);
                    continue;
                }

                monster.Hp -= HpPerSecond;
            }

            if (kind.DisappearAfterSecondsMana)
            {
                monster.Mp = Math.Max(0, monster.Mp - ManaPerSecond);
                if (monster.Mp == 0)
                {
                    (emptied ??= new()).Add(monster);
                }
            }
        }

        foreach (var monster in wornOut ?? [])
        {
            await monster.DieByOwnHandAsync(buffService, gameEvents);
        }

        foreach (var monster in emptied ?? [])
        {
            await monster.DieByOwnHandAsync(buffService, gameEvents);
            await summons.SummonOutOfMpAsync(monster);
        }

        await WearNpcsAwayAsync(map, now);
    }

    // Tart Hapendam's quest Guard: the 3 HP it regains every other second make its 300 HP last the 85.6 s it stays.
    // The timer flag alone says too little: NPC 2351 has it with 14972 HP and is never seen to leave.
    private async Task WearNpcsAwayAsync(MapInstance map, Instant now)
    {
        List<NpcComponentBundle>? wornOut = null;
        foreach (var npc in map.EnumerateNpcs())
        {
            if (npc is not { RespawnsAnywhere: true, IsAlive: true, NpcMonster.DisappearAfterSeconds: true }
                || now - npc.LastWornAt < Interval)
            {
                continue;
            }

            // Just back after its few seconds away, it starts its first second whole.
            if (now - npc.LastWornAt >= Interval * 2)
            {
                npc.LastWornAt = now;
                continue;
            }

            npc.LastWornAt += Interval;
            if (npc.Hp <= HpPerSecond)
            {
                (wornOut ??= new()).Add(npc);
                continue;
            }

            npc.Hp -= HpPerSecond;
        }

        foreach (var npc in wornOut ?? [])
        {
            await npc.DieByOwnHandAsync(buffService, gameEvents);
        }
    }
}
