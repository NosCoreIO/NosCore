//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;
using NosCore.PathFinder.Interfaces;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.BattleService.MonsterBehaviours;

// A hostile entity without a target takes the closest enemy within its NoticeRange. Two-faction
// rule: NPCs and players are on one side, monsters on the other. NPCs and the monsters summoned
// to their side scan the monster pool, a player's summons its owner's PvP opponents too, and an NPC of
// one side the NPCs of the other; monsters scan players with their pets and partners, and inside
// instances NPCs too, and just take the closest, no player preference.
public sealed class NoticeBehaviour(
    IAggroService aggroService,
    IMonsterTargetResolver targets,
    ISessionRegistry sessionRegistry,
    IHeuristic distanceCalculator,
    IBuffService buffService,
    List<ItemTargetMonsterDto> targetMonsters) : IMonsterBehaviour
{
    // The exclamation mark over the monster's head, seen by the player it noticed or whose pet or partner it noticed.
    private const int NoticedEffect = 5000;

    public int Order => 400;

    public async ValueTask<BehaviourOutcome> RunAsync(INonPlayableEntity entity, IAliveEntity? target)
    {
        if (target != null || !entity.IsHostile || DetectNearbyEnemy(entity) is not { } noticed)
        {
            return BehaviourOutcome.PassOn(target);
        }

        aggroService.Engage(entity, noticed);
        target = targets.CurrentTarget(entity);
        var player = noticed switch
        {
            PlayerComponentBundle seen => seen,
            MateComponentBundle mate => mate.OwnerOnMap(),
            _ => (PlayerComponentBundle?)null,
        };
        if (player is { } warned && !entity.NpcMonster.NoAggresiveIcon)
        {
            await warned.SendPacketAsync(entity.GenerateEff(NoticedEffect));
        }

        return BehaviourOutcome.PassOn(target);
    }

    // Only the monster's own notice is skipped: a player who hits it still draws its aggro.
    private bool IgnoredUntilAttacked(INonPlayableEntity entity, MapInstance map, PlayerComponentBundle player, double distance) =>
        map.Kind.IsOpenWorld
            && buffService.HasEffect(player, BCardEffect.SpecialBehaviourMonstersIgnoreUntilAttacked)
        || targets.IsOutOfSight(player, distance)
        || WearsAnAmuletThatFools(entity, player);

    private bool WearsAnAmuletThatFools(INonPlayableEntity entity, PlayerComponentBundle player) =>
        targetMonsters.Any(t => t.NpcMonsterVNum == entity.NpcMonster.NpcMonsterVNum)
        && player.Inventory.LoadBySlotAndType((short)EquipmentType.Amulet, NoscorePocketType.Wear)?.ItemInstance.ItemVNum is { } amulet
        && targetMonsters.Any(t => t.ItemVNum == amulet && t.NpcMonsterVNum == entity.NpcMonster.NpcMonsterVNum);

    private IAliveEntity? DetectNearbyEnemy(INonPlayableEntity entity)
    {
        var map = entity.MapInstance;
        if (map == null) return null;

        var range = (int)Math.Max(entity.NpcMonster.NoticeRange, (short)1);
        IAliveEntity? best = null;
        var bestDistance = double.MaxValue;
        var from = (entity.PositionX, entity.PositionY);

        // Distance first: it is one read, and most candidates are out of range.
        bool Closer(PositionComponent at, out double distance)
        {
            distance = distanceCalculator.GetDistance(from, (at.PositionX, at.PositionY));
            return distance <= range && distance < bestDistance;
        }

        if (entity.FightsForPlayers())
        {
            foreach (var monster in map.EnumerateMonsters())
            {
                if (!Closer(monster, out var d)
                    || !monster.IsAlive || monster.NpcMonster == null || monster.FightsForPlayers()) continue;
                bestDistance = d;
                best = monster;
            }

            foreach (var session in sessionRegistry.GetClientSessionsByMapInstance(entity.MapInstanceId))
            {
                if (!session.HasPlayerEntity) continue;
                var opponent = session.Character;
                if (!Closer(opponent, out var d) || targets.IsHiddenFrom(entity, opponent)
                    || !Hostility.CanAttack(entity, opponent)) continue;
                bestDistance = d;
                best = opponent;
            }

            if (entity is not NpcComponentBundle { Faction: not FactionType.Neutral })
            {
                return best;
            }

            foreach (var npc in map.EnumerateNpcs())
            {
                if (!Closer(npc, out var d) || !Hostility.CanAttack(entity, npc)) continue;
                bestDistance = d;
                best = npc;
            }
            return best;
        }

        foreach (var session in sessionRegistry.GetClientSessionsByMapInstance(entity.MapInstanceId))
        {
            if (!session.HasPlayerEntity) continue;
            var player = session.Character;
            // Nothing that happens on the map is sent to a player before they have arrived.
            if (player.IsChangingMapInstance || targets.IsHiddenFrom(entity, player) || Hostility.AreOnTheSameSide(entity, player)) continue;
            if (Closer(player, out var d) && player.IsAlive && !IgnoredUntilAttacked(entity, map, player, d))
            {
                bestDistance = d;
                best = player;
            }

            foreach (var mate in player.Mates.Values)
            {
                if (mate.Entity is { } companion && Closer(companion, out d) && companion.IsAlive && !IgnoredUntilAttacked(entity, map, player, d))
                {
                    bestDistance = d;
                    best = companion;
                }
            }
        }
        // On open maps a monster leaves NPCs alone unless they hit it first, which its aggro list covers.
        if (map.Kind.IsOpenWorld)
        {
            return best;
        }

        foreach (var npc in map.EnumerateNpcs())
        {
            if (!Closer(npc, out var d) || !npc.IsAlive || npc.NpcMonster == null) continue;
            bestDistance = d;
            best = npc;
        }
        return best;
    }
}
