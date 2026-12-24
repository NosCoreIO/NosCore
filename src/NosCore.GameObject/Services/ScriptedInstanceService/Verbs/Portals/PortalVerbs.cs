//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Portals;

public sealed record SpawnPortalVerb(int FromRoom, Spot At, int ToRoom, Spot Arrival, bool Locked);

public sealed record SpawnTeamPortalVerb(int Room, Spot At, Spot Arrival);

public sealed record UnlockPortalVerb(int FromRoom, int ToRoom);

public sealed record LockPortalVerb(int FromRoom, int ToRoom);

public sealed record IsPortalOpenQuery(int FromRoom, int ToRoom);

public sealed record SpawnExitVerb(int Room, Spot At, bool Locked);

public sealed record UnlockExitVerb(int Room);

public sealed record SpawnWayOutVerb(int Room, Spot At);

public sealed record TeleportVerb(int Room, Spot From, short Radius, Spot To);

public sealed record BringEveryoneVerb(int FromRoom, int ToRoom, Spot To);

public sealed record TeleportRandomPlayersVerb(int Room, short Count, Spot To, Game18NConstString? Says);
