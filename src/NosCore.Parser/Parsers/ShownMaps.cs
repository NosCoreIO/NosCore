//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.MiniMap;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.Parser.Parsers
{
    // On arrival the at packet names the grid the client loads and the c_map after it names the map the
    // player is on. They differ where the server shows one grid under several ids, each its own map:
    // the soulstone rooms (at 2107, c_map 2112 for the Grey Soulstone's room) and Sunny Meadows' hidden
    // chicken place (at 2104, c_map 2110). What the capture sees there belongs to the shown map.
    public static class ShownMaps
    {
        // Shown maps that exist even when the packet trace never enters them, with the grid each is drawn on
        // and its music: Dragon Cavern Path, where Lord Draco's raid gate stands.
        public static readonly IReadOnlyDictionary<short, (short GridMapId, int Music)> Known =
            new Dictionary<short, (short GridMapId, int Music)>
            {
                [2567] = (2553, 66),
            };

        // Moves map along the capture; true when the packet was an arrival.
        public static bool Follow(IPacket packet, ref short map)
        {
            switch (packet)
            {
                case AtPacket at:
                    map = at.MapId;
                    return true;
                case CMapPacket { IsEntering: true } shown:
                    map = shown.Id;
                    return true;
                default:
                    return false;
            }
        }

        // Every map the capture only ever shows under another map's grid, with the at packet that loaded
        // that grid. A map also entered on its own grid keeps it.
        public static Dictionary<short, AtPacket> Grids(IEnumerable<IPacket> packets)
        {
            var grids = new Dictionary<short, AtPacket>();
            var ownGrid = new HashSet<short>();
            AtPacket? arrival = null;
            foreach (var packet in packets)
            {
                switch (packet)
                {
                    case AtPacket at:
                        arrival = at;
                        break;
                    case CMapPacket { IsEntering: true } shown when arrival is { } loaded:
                        if (shown.Id != loaded.MapId)
                        {
                            grids.TryAdd(shown.Id, loaded);
                        }
                        else
                        {
                            ownGrid.Add(shown.Id);
                        }

                        arrival = null;
                        break;
                }
            }

            grids.Keys.Where(ownGrid.Contains).ToList().ForEach(map => grids.Remove(map));
            return grids;
        }
    }
}
