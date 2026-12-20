//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Instances.Abstractions;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Lockers;

// CountedVNum: only that monster's deaths count; Targets: only the room's targets do; neither: every kill does.
public sealed record SetLockerVerb(int Room, short Count, short? CountedVNum = null, bool Targets = false);

public sealed record LockerLeftQuery(int Room);

public sealed record PlaceButtonVerb(int Room, int Button, Spot At, short OffVNum, short OnVNum, bool Toggles, ButtonKind Kind);

public sealed record RemoveButtonVerb(int Room, int Button);

public sealed record IsButtonOnQuery(int Room, int Button);

public sealed record TimesSwitchedOnQuery(int Room, int Button);
