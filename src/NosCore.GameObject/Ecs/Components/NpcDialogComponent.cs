//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Ecs.Components;

public record struct NpcDialogComponent(NpcDialog? NpcDialog) : IMapScopedComponent<NpcDialogComponent>
{
    public static NpcDialogComponent Fresh => new(null);
}
