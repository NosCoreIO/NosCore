//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Ecs.Components;

// A skill a script has told the monster to cast on its next move, whatever its own chance of casting it.
// A skill that strikes everywhere but one location leaves the spared cell alone. Pending turns false once cast.
public record struct OrderedCastComponent(short SkillVNum, (short X, short Y)? SparedCell, bool Pending);
