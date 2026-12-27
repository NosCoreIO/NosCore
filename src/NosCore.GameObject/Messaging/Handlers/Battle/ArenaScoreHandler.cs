//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    // Keeps the kill and death board of everyone in an arena up to date.
    [UsedImplicitly]
    public sealed class ArenaScoreHandler(ISessionRegistry sessionRegistry)
    {
        [UsedImplicitly]
        public async Task Handle(MapInstanceEnteredEvent evt)
        {
            if (!evt.ClientSession.HasPlayerEntity)
            {
                return;
            }

            if (evt.MapInstance.MapInstanceType == MapInstanceType.ArenaInstance)
            {
                evt.ClientSession.Character.StartArenaStay();
                await RefreshAsync(evt.MapInstance);
            }
            else if (evt.LeftMapInstance?.MapInstanceType == MapInstanceType.ArenaInstance)
            {
                await evt.ClientSession.SendPacketAsync(new AscrPacket { Type = AscrPacketType.Close });
                await RefreshAsync(evt.LeftMapInstance);
            }
        }

        [UsedImplicitly]
        public async Task Handle(EntityDiedEvent evt)
        {
            if (evt.Victim is not PlayerComponentBundle victim || evt.Killer.ControllingPlayer(sessionRegistry) is not { } killer
                || killer.CharacterId == victim.CharacterId)
            {
                return;
            }

            var arena = victim.MapInstance is { MapInstanceType: MapInstanceType.ArenaInstance } map ? map : null;
            killer.CountPvpKill(arena != null);
            victim.CountPvpDeath(arena != null);
            if (arena != null)
            {
                await RefreshAsync(arena);
            }
        }

        private async Task RefreshAsync(MapInstance arena)
        {
            var players = sessionRegistry.GetClientSessionsByMapInstance(arena.MapInstanceId)
                .WherePlayer(p => p.MapInstance?.MapInstanceId == arena.MapInstanceId)
                .Characters()
                .ToList();
            await players.ForEachPlayerAsync(async player =>
            {
                var type = TypeFor(arena, player);
                var team = Team(players, player, type);
                await player.SendPacketAsync(player.GenerateAscr(type, team.Sum(p => p.ArenaStayKills), team.Sum(p => p.ArenaStayDeaths)));
            });
        }

        private static AscrPacketType TypeFor(MapInstance arena, PlayerComponentBundle player) =>
            arena.Map.Arena == ArenaType.Family && player.Family != null ? AscrPacketType.Family
            : player.Group.Count > 1 ? AscrPacketType.Group
            : AscrPacketType.Alone;

        private static IEnumerable<PlayerComponentBundle> Team(List<PlayerComponentBundle> players, PlayerComponentBundle player,
            AscrPacketType type) => type switch
        {
            AscrPacketType.Family => players.Where(p => p.Family?.FamilyId == player.Family?.FamilyId),
            AscrPacketType.Group => players.Where(p => p.CharacterId == player.CharacterId
                || player.Group.ContainsKey(new Tuple<VisualType, long>(VisualType.Player, p.CharacterId))),
            _ => []
        };
    }
}
