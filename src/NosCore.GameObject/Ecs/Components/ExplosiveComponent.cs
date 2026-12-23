//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;

namespace NosCore.GameObject.Ecs.Components;

// A meteorite or a bomb called by a skill: it stays where it is and, once ExplodesAt passes, strikes
// everyone around it with its own skill and is gone. Without a time it waits for its caster.
public record struct ExplosiveComponent(Instant? ExplodesAt, short SkillVNum);
