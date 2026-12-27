//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Services.ArenaService
{
    // The kill and death board each player in an arena sees, with their party's or family's totals.
    public interface IArenaBoardService
    {
        Task RefreshAsync(MapInstance arena);

        // Every arena one of the players stands in, for a party that changed; players elsewhere have no board.
        Task RefreshAsync(IEnumerable<PlayerComponentBundle> players);
    }
}
