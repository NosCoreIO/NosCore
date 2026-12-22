//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using Arch.Core;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.BattleService.KillRewards;

public sealed record MonsterKill(IAliveEntity Victim, IAliveEntity? Killer, NpcMonsterDto Mob, MapInstance Map,
    IReadOnlyDictionary<Entity, int> Hits, long? FirstHitCharacterId)
{
    // Hits are keyed by entity handle, so each one is walked back to a player on the victim's map.
    public bool TryFindPlayer(Entity handle, out PlayerComponentBundle player)
    {
        if (Victim.MapInstance is { } map && map.EcsWorld.IsAlive(handle)
            && map.EcsWorld.TryGetComponent<EntityIdentityComponent>(handle) is { VisualType: VisualType.Player })
        {
            player = new PlayerComponentBundle(handle, map.EcsWorld);
            return true;
        }

        player = default;
        return false;
    }

    public List<PlayerComponentBundle> Attackers()
    {
        var attackers = new List<PlayerComponentBundle>();
        foreach (var handle in Hits.Keys)
        {
            if (TryFindPlayer(handle, out var player))
            {
                attackers.Add(player);
            }
        }

        return attackers;
    }

    public PlayerComponentBundle? TopDamageDealer()
    {
        PlayerComponentBundle? topDamageDealer = null;
        var topDamage = 0;
        foreach (var (handle, damage) in Hits)
        {
            if (damage > topDamage && TryFindPlayer(handle, out var player))
            {
                topDamage = damage;
                topDamageDealer = player;
            }
        }

        return topDamageDealer;
    }

    // In Glacernon and on elite monsters nothing falls to the ground: loot goes into every attacker's bag.
    // A kill only mates fought has no bag to fill, so its loot falls as usual.
    public bool SharesLoot() =>
        (Map.IsAct4 || Mob.MonsterType == MonsterType.Elite) && Attackers().Count > 0;
}
