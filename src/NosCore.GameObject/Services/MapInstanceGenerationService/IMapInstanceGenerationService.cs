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
        Task RemoveMapAsync(Guid guid);

        // For a map its owner takes along when they leave: visitors logging out at that moment are saved first.
        Task RemoveMapAsync(Guid guid, ClientSession owner);
        MapInstance CreateMapInstance(Map.Map map, Guid guid, bool shopAllowed, MapInstanceType normalInstance);
    }
}
