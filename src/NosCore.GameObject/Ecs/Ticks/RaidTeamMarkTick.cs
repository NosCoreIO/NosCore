//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Networking;
using NosCore.Networking.SessionGroup.ChannelMatcher;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Ecs.Ticks;

// The team sees its own marks, everyone else on the map sees those of a team that is not theirs.
[MapTick(211)]
public sealed class RaidTeamMarkTick : IMapTick
{
    private const short OtherTeamsMember = 828;
    private const short OtherTeamsLeader = 829;
    private const short Member = 830;
    private const short Leader = 831;

    private readonly RaidTeamMarkSystem _system = new();
    private readonly List<RaidTeamMark> _due = new();

    public async Task TickAsync(MapInstance map, Instant now)
    {
        _due.Clear();
        _system.TakeDue(map.EcsWorld, now, _due);
        foreach (var mark in _due)
        {
            var team = mark.Team.Values.Select(s => s.Item2).Where(s => s.MapInstance == map).ToList();
            var own = Effect(mark, mark.Leads ? Leader : Member);
            await team.ForEachPlayerAsync(viewer => viewer.SendPacketAsync(own));

            await map.SendPacketAsync(Effect(mark, mark.Leads ? OtherTeamsLeader : OtherTeamsMember),
                new EveryoneExcept(team.Select(s => s.Channel?.Id).OfType<string>().ToHashSet()));
        }
    }

    private static EffectPacket Effect(RaidTeamMark mark, short id) =>
        new() { EffectType = VisualType.Player, VisualEntityId = mark.CharacterId, Id = id };
}
