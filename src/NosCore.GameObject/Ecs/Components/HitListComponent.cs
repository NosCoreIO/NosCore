//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Concurrent;
using Arch.Core;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Ecs.Components;

// Damage each attacker has landed, shared out as rewards when the entity dies, and the first
// player credited with a blow, whose side gets the full experience.
public record struct HitListComponent(ConcurrentDictionary<Entity, int> HitList, long? FirstHitCharacterId = null)
    : IMapScopedComponent<HitListComponent>
{
    public static HitListComponent Fresh => new(new ConcurrentDictionary<Entity, int>());
}
