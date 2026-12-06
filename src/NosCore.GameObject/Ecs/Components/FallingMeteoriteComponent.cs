//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;

namespace NosCore.GameObject.Ecs.Components;

// A meteorite called by a skill: it stays where it landed and, once FallsAt passes, strikes
// everyone around it with its own skill and is gone.
public record struct FallingMeteoriteComponent(Instant FallsAt, short SkillVNum);
