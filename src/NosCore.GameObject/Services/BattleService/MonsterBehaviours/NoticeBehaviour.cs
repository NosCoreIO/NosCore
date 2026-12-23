//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.PathFinder.Interfaces;

namespace NosCore.GameObject.Services.BattleService.MonsterBehaviours;

// A hostile entity without a target takes the closest enemy within its NoticeRange. Two-faction
// rule: NPCs and players are on one side, monsters on the other. NPCs and the monsters summoned
// to their side scan the monster pool, and a player's summons its owner's PvP opponents too; monsters scan players, and inside instances NPCs too, and
// just take the closest, no player preference.
public sealed class NoticeBehaviour(
    IAggroService aggroService,
    IMonsterTargetResolver targets,
    ISessionRegistry sessionRegistry,
    IHeuristic distanceCalculator,
    IBuffService buffService) : IMonsterBehaviour
{
    // The exclamation mark the noticed player sees over the monster's head.
    private const int NoticedEffect = 5000;

    public int Order => 400;

    public async ValueTask<BehaviourOutcome> RunAsync(INonPlayableEntity entity, IAliveEntity? target)
    {
        if (target != null || !entity.IsHostile || DetectNearbyEnemy(entity) is not { } noticed)
        {
            return BehaviourOutcome.PassOn(target);
        }

        aggroService.AddThreat(entity, noticed, 1);
        target = targets.CurrentTarget(entity);
        if (noticed is PlayerComponentBundle player && !entity.NpcMonster.NoAggresiveIcon)
        {
            await player.SendPacketAsync(entity.GenerateEff(NoticedEffect));
        }

        return BehaviourOutcome.PassOn(target);
    }

    // Only the monster's own notice is skipped: a player who hits it still draws its aggro.
    private bool IgnoredUntilAttacked(MapInstance map, PlayerComponentBundle player, double distance) =>
        map.Kind.IsOpenWorld
            && buffService.HasEffect(player, BCardEffect.SpecialBehaviourMonstersIgnoreUntilAttacked)
        || targets.IsOutOfSight(player, distance);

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
            return best;
        }

        foreach (var session in sessionRegistry.GetClientSessionsByMapInstance(entity.MapInstanceId))
        {
            if (!session.HasPlayerEntity) continue;
            var player = session.Character;
            if (!Closer(player, out var d) || !player.IsAlive || targets.IsHiddenFrom(entity, player)
                || IgnoredUntilAttacked(map, player, d) || Hostility.AreOnTheSameSide(entity, player)) continue;
            bestDistance = d;
            best = player;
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
