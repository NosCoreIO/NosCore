//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Clock;

public sealed record StartClockVerb(TimeSpan Limit);

public sealed record AddClockTimeVerb(TimeSpan Extra);

public sealed record StartRoomClockVerb(int Room, TimeSpan Length);

public sealed record StopRoomClockVerb(int Room);

public sealed record RoomClockOfQuery(int Room);
