//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Arch.Core;

namespace NosCore.GameObject.Ecs;

public sealed record EntityPlace(MapWorld World, Entity Entity);

// Where an entity that changes world (a player changing map) is now. Every bundle built for
// it shares this object, so a bundle taken before a map change reads the entity it has now.
public sealed class EntityLocation(MapWorld world, Entity entity)
{
    private volatile EntityPlace _current = new(world, entity);

    public EntityPlace Current => _current;

    public void MoveTo(MapWorld world, Entity entity) => _current = new EntityPlace(world, entity);
}
