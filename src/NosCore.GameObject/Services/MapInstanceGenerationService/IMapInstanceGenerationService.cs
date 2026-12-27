//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Networking.ClientSession;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MapInstanceGenerationService
{
    public interface IMapInstanceGeneratorService
    {
        Task AddMapInstanceAsync(MapInstance mapInstance, bool withMapPortals = true);
        Task InitializeAsync();

        // Players logging out on the map at that moment are saved first, except the one whose own leaving removes it.
        Task RemoveMapAsync(Guid guid, ClientSession? leaving = null);

        MapInstance CreateMapInstance(Map.Map map, Guid guid, bool shopAllowed, MapInstanceType normalInstance);
    }
}
