//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Parser.Parsers
{
    // The champion levels an area lets in, as the client's refusals and the Land of Life's menu name them.
    public static class MapChampionLevels
    {
        public static (byte Minimum, byte? Maximum) Of(short mapId) => mapId switch
        {
            >= 265 and <= 283 => (60, null), // The invaded Western Mine and the Undercity.
            >= 293 and <= 298 or >= 300 and <= 307 => (80, null), // Dimensio's Lab, the dimensions and the rifts.
            2628 or >= 2630 and <= 2638 or 2640 or 2641 or >= 2644 and <= 2648 => (10, null), // Moritius and the Celestial Spire.
            2750 => (30, 64),
            2751 => (60, 82),
            2758 => (80, 90),
            _ => (0, null),
        };
    }
}
