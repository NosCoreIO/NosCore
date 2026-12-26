//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Map;
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    public static class MapSpots
    {
        public static readonly IReadOnlyDictionary<MapSpotType, (short MapId, short X, short Y, short Size)> All =
            new Dictionary<MapSpotType, (short MapId, short X, short Y, short Size)>
            {
                [MapSpotType.Act4ShipLandingAngel] = (130, 10, 36, 5),
                [MapSpotType.Act4ShipLandingDemon] = (131, 10, 36, 5),
                [MapSpotType.Act4RaidGate] = (134, 139, 99, 1),
                [MapSpotType.Act4RaidReturn] = (134, 139, 100, 1),
                [MapSpotType.Act4GuardianAngel] = (132, 114, 92, 1),
                [MapSpotType.Act4GuardianDemon] = (133, 20, 95, 1),
                [MapSpotType.Act5ShipLanding] = (170, 127, 47, 3),
                [MapSpotType.MoritiusShipLanding] = (2631, 7, 46, 1),
                [MapSpotType.MinilandArrival] = (20001, 5, 8, 1),
                [MapSpotType.SunsetCliff] = (98, 15, 24, 1),
            };
    }
}
