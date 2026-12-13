//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Infrastructure;

namespace NosCore.GameObject.Services.MapSpotService
{
    public interface IMapSpotCatalog
    {
        MapSpotDto? Find(MapSpotType type);
    }

    public class MapSpotCatalog(List<MapSpotDto> mapSpots) : IMapSpotCatalog, ISingletonService
    {
        private readonly Dictionary<MapSpotType, MapSpotDto> _spots = mapSpots.ToDictionary(s => s.MapSpotType);

        public MapSpotDto? Find(MapSpotType type) => _spots.GetValueOrDefault(type);
    }
}
