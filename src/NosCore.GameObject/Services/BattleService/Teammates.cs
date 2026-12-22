//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.ArenaService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using NosCore.Core.Observability;

namespace NosCore.GameObject.Services.BattleService;

// Who a support skill reaches besides its caster.
public static class Teammates
{
    // The caster, the friendly players around it and the pets and partners those players have out.
    private static bool SameFaction(IAliveEntity a, IAliveEntity b) =>
        (a as MonsterComponentBundle?)?.Faction == (b as MonsterComponentBundle?)?.Faction
        && a.FightsForPlayers() == b.FightsForPlayers();

    public static IReadOnlyList<IAliveEntity> Of(IAliveEntity origin, MapInstance mapInstance, ISessionRegistry sessionRegistry)
    {
        var team = new List<IAliveEntity> { origin };
        var leader = origin switch
        {
            PlayerComponentBundle player => player,
            MateComponentBundle mate => mate.Owner(sessionRegistry),
            _ => null,
        };
        if (leader is not { } owner)
        {
            return team;
        }

        bool Joins(IAliveEntity member) =>
            member.IsAlive && ReferenceEquals(member.MapInstance, mapInstance)
            && !(member.VisualType == origin.VisualType && member.VisualId == origin.VisualId);

        if (Joins(owner))
        {
            team.Add(owner);
        }

        team.AddRange(owner.Mates.Values.Select(m => m.Entity).OfType<IAliveEntity>().Where(Joins));
        return team;
    }

    public static IReadOnlyList<IAliveEntity> FriendliesAround(IAliveEntity origin, MapInstance mapInstance, short range,
        ISessionRegistry sessionRegistry)
    {
        bool InRange(IAliveEntity entity) =>
            Math.Abs(entity.PositionX - origin.PositionX) <= range && Math.Abs(entity.PositionY - origin.PositionY) <= range;

        var friendlies = new List<IAliveEntity> { origin };
        if (origin is MonsterComponentBundle or NpcComponentBundle)
        {
            IEnumerable<IAliveEntity> side = origin is MonsterComponentBundle
                ? mapInstance.EnumerateMonsters().Select(m => (IAliveEntity)m)
                : mapInstance.EnumerateNpcs().Select(n => (IAliveEntity)n);
            friendlies.AddRange(side.Where(e => e.IsAlive && e.VisualId != origin.VisualId && InRange(e)
                && SameFaction(origin, e)));
            return friendlies;
        }
        foreach (var session in sessionRegistry.GetClientSessionsByMapInstance(mapInstance.MapInstanceId))
        {
            if (!session.HasPlayerEntity) continue;
            var player = session.Character;
            var isCaster = player.VisualId == origin.VisualId && origin is PlayerComponentBundle;
            if (!isCaster && (!player.IsAlive || Hostility.CanAttack(origin, player))) continue;
            if (!isCaster && InRange(player))
            {
                friendlies.Add(player);
            }

            foreach (var mate in player.Mates.Values)
            {
                if (mate.Entity is { IsAlive: true } entity && ReferenceEquals(entity.MapInstance, mapInstance) && InRange(entity)
                    && !(origin is MateComponentBundle && entity.VisualId == origin.VisualId))
                {
                    friendlies.Add(entity);
                }
            }
        }

        return friendlies;
    }
}
