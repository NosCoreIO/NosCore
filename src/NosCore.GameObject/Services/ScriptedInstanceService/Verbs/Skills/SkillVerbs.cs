//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Instances.Abstractions;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Skills;

public sealed record CastVerb(int Room, short VNum, short Skill);

public sealed record LeapVerb(int Room, short VNum, short Skill);

public sealed record MarkLandingVerb(int Room, short VNum, short Effect);

public sealed record LandVerb(int Room, short VNum);

public sealed record JumpVerb(int Room, short VNum, Spot To, short Skill);
