//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using Arch.Core;
using NodaTime;
using NosCore.GameObject.Ecs.Components;

namespace NosCore.GameObject.Ecs.Systems;

// Standing regeneration waits for 4 seconds without damage; without it the bar refills mid-fight.
public class RegenerationSystem
{
    private static readonly Duration Interval = Duration.FromSeconds(2);
    private static readonly Duration StandingDefenceGrace = Duration.FromSeconds(4);

    private readonly QueryDescription _playerQuery = new QueryDescription()
        .WithAll<PlayerComponent, HealthComponent, ManaComponent, VisualComponent, TimingComponent>();

    private readonly QueryDescription _npcQuery = new QueryDescription()
        .WithAll<ScriptedNpcComponent, HealthComponent, TimingComponent>()
        .WithNone<SummonerComponent>();

    // Lists the players whose regeneration step has come and starts their next interval.
    public void FindDue(MapWorld world, Instant now, List<Entity> due)
    {
        world.Exclusive(w => w.Query(in _playerQuery, (Entity entity, ref HealthComponent health, ref ManaComponent mana,
            ref VisualComponent visual, ref TimingComponent timing) =>
        {
            if (!health.IsAlive)
            {
                return;
            }

            if (timing.LastRegen == Instant.MinValue)
            {
                timing = timing with { LastRegen = now };
            }

            if (now - timing.LastRegen < Interval)
            {
                return;
            }

            timing = timing with { LastRegen = now };
            if (!visual.IsSitting && now - timing.LastDamaged < StandingDefenceGrace)
            {
                return;
            }

            due.Add(entity);
        }));
    }

    // An NPC regains a hundredth of its HP on every step, also while it fights; monsters regain nothing.
    public void RegenerateNpcs(MapWorld world, Instant now)
    {
        world.Exclusive(w => w.Query(in _npcQuery, (ref HealthComponent health, ref TimingComponent timing) =>
        {
            if (timing.LastRegen == Instant.MinValue)
            {
                timing = timing with { LastRegen = now };
            }

            if (now - timing.LastRegen < Interval)
            {
                return;
            }

            // Stepping by the interval keeps a two second rhythm on a slower map loop.
            timing = timing with { LastRegen = now - timing.LastRegen < Interval * 2 ? timing.LastRegen + Interval : now };
            if (health.IsAlive && health.Hp < health.MaxHp)
            {
                health = health with { Hp = Math.Min(health.MaxHp, health.Hp + health.MaxHp / 100) };
            }
        }));
    }
}
