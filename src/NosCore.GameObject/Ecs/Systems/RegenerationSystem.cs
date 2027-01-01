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
        .WithNone<SummonerComponent, ExpiryComponent>();

    private readonly QueryDescription _monsterQuery = new QueryDescription()
        .WithAll<ScriptedMonsterComponent, NpcStateComponent, HealthComponent, ManaComponent, TimingComponent>();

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

    // An NPC regains a hundredth of its HP on every step, also while it fights.
    public void RegenerateNpcs(MapWorld world, Instant now)
    {
        world.Exclusive(w => w.Query(in _npcQuery, (ref HealthComponent health, ref TimingComponent timing) =>
        {
            if (!StepIsDue(ref timing, now))
            {
                return;
            }

            if (health.IsAlive && health.Hp < health.MaxHp)
            {
                health = health with { Hp = Math.Min(health.MaxHp, health.Hp + health.MaxHp / 100) };
            }
        }));
    }

    // The monsters flagged for it, most raid bosses among them, regain a fiftieth of their MP on every step.
    // Packet traces show their HP untouched by it.
    public void RegenerateMonsters(MapWorld world, Instant now)
    {
        world.Exclusive(w => w.Query(in _monsterQuery, (ref NpcStateComponent state, ref HealthComponent health,
            ref ManaComponent mana, ref TimingComponent timing) =>
        {
            if (!state.NpcMonster.RegenerateHpOverTime || !StepIsDue(ref timing, now))
            {
                return;
            }

            if (health.IsAlive && mana.Mp < mana.MaxMp)
            {
                mana = mana with { Mp = Math.Min(mana.MaxMp, mana.Mp + mana.MaxMp / 50) };
            }
        }));
    }

    // Stepping by the interval keeps a two second rhythm on a slower map loop.
    private static bool StepIsDue(ref TimingComponent timing, Instant now)
    {
        if (timing.LastRegen == Instant.MinValue)
        {
            timing = timing with { LastRegen = now };
        }

        if (now - timing.LastRegen < Interval)
        {
            return false;
        }

        timing = timing with { LastRegen = now - timing.LastRegen < Interval * 2 ? timing.LastRegen + Interval : now };
        return true;
    }
}
