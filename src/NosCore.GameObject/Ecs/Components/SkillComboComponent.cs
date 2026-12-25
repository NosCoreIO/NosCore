//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Ecs.Components;

// How many times in a row the player has used the same targeted skill, for its combo, and when it last did.
public record struct SkillComboComponent(short ComboSkillVnum, short ComboHit, Instant ComboUsedAt) : IMapScopedComponent<SkillComboComponent>
{
    public static SkillComboComponent Fresh => new(0, 0, Instant.MinValue);
}
