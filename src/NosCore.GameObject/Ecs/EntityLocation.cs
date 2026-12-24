//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Arch.Core;
using NosCore.GameObject.Ecs.Components;

namespace NosCore.GameObject.Ecs;

public sealed record EntityPlace(MapWorld World, Entity Entity);

public sealed record DepartedIdentity(EntityIdentityComponent? Identity, NameComponent? Name, PlayerComponent? Player)
{
    public T? Get<T>() where T : struct =>
        Identity is T identity ? identity : Name is T name ? name : Player is T player ? player : null;
}

// Where an entity that changes world (a player changing map) is now. Every bundle built for
// it shares this object, so a bundle taken before a map change reads the entity it has now.
public sealed class EntityLocation(MapWorld world, Entity entity)
{
    private volatile EntityPlace _current = new(world, entity);

    public EntityPlace Current => _current;

    // Set once the entity has left for good.
    public DepartedIdentity? Departed { get; set; }

    public void MoveTo(MapWorld world, Entity entity) => _current = new EntityPlace(world, entity);
}
