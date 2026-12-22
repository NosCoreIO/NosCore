//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.ServerPackets.Player;
using System.Collections.Generic;

namespace NosCore.GameObject.Services.MapChangeService.Arrival;

// A player who has just been moved onto a map, and what the move decided on the way.
public sealed record MapArrival(ClientSession Session, PlayerComponentBundle Character, MapInstance From, MapInstance To,
    bool WasOnMap, IReadOnlyList<(Mate Mate, short X, short Y)> Placement, IReadOnlyList<Mate> TeamMates, Group? Group,
    TitleInfoPacket TitInfo, Instant ArrivedAt);
