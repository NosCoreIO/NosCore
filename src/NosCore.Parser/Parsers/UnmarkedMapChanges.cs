//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NosCore.Packets.ClientPackets.CharacterSelectionScreen;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Portals;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Visibility;

namespace NosCore.Parser.Parsers
{
    // packet.txt sometimes goes on to another map without the arrival that names it: a new login whose at
    // packet was cut, or a walk onto another map. A login, or something shown outside the grid the capture
    // last loaded, starts such a stretch; up to the next arrival, the NPCs, monsters and portals it shows
    // are on a map nobody named and are left out. Talks and shops stay, as the NPC they name can still be
    // found by its dialog.
    public static class UnmarkedMapChanges
    {
        public static void Drop(List<IPacket> packets, IReadOnlyDictionary<short, (short Width, short Height)> grids)
        {
            var lost = new HashSet<IPacket>(ReferenceEqualityComparer.Instance);
            (short Width, short Height)? grid = null;
            var offMap = false;
            foreach (var packet in packets)
            {
                switch (packet)
                {
                    case AtPacket at:
                        grid = grids.TryGetValue(at.MapId, out var size) ? size : null;
                        offMap = false;
                        continue;
                    case CMapPacket { IsEntering: true } shown:
                        grid = grids.TryGetValue(shown.Id, out var own) ? own : grid;
                        offMap = false;
                        continue;
                    case GameStartPacket:
                        offMap = true;
                        break;
                    case InPacket entity:
                        offMap |= Outside(grid, entity.PositionX, entity.PositionY);
                        break;
                    case MovePacket move:
                        offMap |= Outside(grid, move.MapX, move.MapY);
                        break;
                    case GpPacket portal:
                        offMap |= Outside(grid, portal.SourceX, portal.SourceY);
                        break;
                }

                if (offMap && packet is InPacket or MovePacket or GpPacket)
                {
                    lost.Add(packet);
                }
            }

            packets.RemoveAll(lost.Contains);
        }

        private static bool Outside((short Width, short Height)? grid, short x, short y) =>
            grid is { } bounds && (x < 0 || y < 0 || x >= bounds.Width || y >= bounds.Height);

        // A map file starts with the width and height of its grid.
        public static Dictionary<short, (short Width, short Height)> ReadGrids(string mapFolder) =>
            new DirectoryInfo(mapFolder).GetFiles()
                .Where(file => short.TryParse(file.Name, out _) && file.Length >= 4)
                .ToDictionary(file => short.Parse(file.Name), file =>
                {
                    Span<byte> header = stackalloc byte[4];
                    using var stream = file.OpenRead();
                    stream.ReadExactly(header);
                    return (BitConverter.ToInt16(header[..2]), BitConverter.ToInt16(header[2..]));
                });
    }
}
