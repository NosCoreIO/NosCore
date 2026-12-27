//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.ArenaService
{
    public sealed class ArenaBoardService(ISessionRegistry sessionRegistry) : IArenaBoardService, ISingletonService
    {
        public async Task RefreshAsync(MapInstance arena)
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

        public async Task RefreshAsync(IEnumerable<PlayerComponentBundle> players)
        {
            var arenas = players.Where(p => !p.HasLeft).Select(p => p.MapInstance).OfType<MapInstance>()
                .Where(m => m.MapInstanceType == MapInstanceType.ArenaInstance).Distinct().ToList();
            foreach (var arena in arenas)
            {
                await RefreshAsync(arena);
            }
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
