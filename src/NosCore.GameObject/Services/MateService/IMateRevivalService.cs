//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Services.MateService
{
    public interface IMateRevivalService
    {
        Task KnockOutAsync(PlayerComponentBundle owner, Mate mate);

        Task TickAsync(MapInstance mapInstance);

        // The team comes back beside an owner who gets up where they fell.
        Task RejoinOwnerAsync(PlayerComponentBundle owner, short x, short y);

        // Whoever still waits for its revival stands up as its owner enters their Miniland, with next to nothing.
        Task GetUpAtHomeAsync(PlayerComponentBundle owner, MapInstance destination);
    }
}
