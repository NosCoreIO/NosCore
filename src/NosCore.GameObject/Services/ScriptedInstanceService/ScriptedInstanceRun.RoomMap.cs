//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.TimeSpaces;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    // The map of rooms the client draws.
    public partial class ScriptedInstanceRun
    {
        private readonly HashSet<long> _shownRoomMap = [];

        // A player's first room shows them every room and opens the map; a room found later is
        // filled in for the whole run.
        // True when this is the player's first sight of the room map, which then still needs its window.
        private bool DrawRoomMap(ClientSession session, int room, bool discovered)
        {
            var rooms = _script.Definition.Rooms;
            if (rooms.FirstOrDefault(r => r.Key == room) is not { } current)
            {
                return false;
            }

            if (!_host.DrawsRoomMap)
            {
                var marker = _host.RoomMarker switch
                {
                    RoomMarker.Room => new RsfpPacket { MapX = current.IndexX, MapY = current.IndexY },
                    RoomMarker.Cleared => new RsfpPacket { MapX = 0, MapY = -1 },
                    _ => null,
                };
                if (marker != null)
                {
                    _pending.Add(() => session.SendPacketAsync(marker));
                }

                return false;
            }

            var firstSight = _shownRoomMap.Add(session.Character.CharacterId);
            var packets = new List<IPacket>();
            if (firstSight)
            {
                packets.AddRange(rooms.Select(GenerateRoom));
            }
            else if (discovered)
            {
                var found = GenerateRoom(current);
                _pending.Add(() => BroadcastAsync(found));
            }

            packets.Add(new RsfpPacket { MapX = current.IndexX, MapY = current.IndexY });
            _pending.Add(() => session.SendPacketsAsync(packets));
            return firstSight;
        }

        // The window is as wide and as tall as the grid the rooms are drawn on.
        public RsfmPacket GenerateRoomMapWindow(RsfmPacketType type)
        {
            var rooms = _script.Definition.Rooms;
            return new RsfmPacket
            {
                TimeSpaceId = _script.Definition.Id,
                Type = type,
                Width = (short)(rooms.Count == 0 ? 0 : rooms.Max(r => r.IndexX) + 1),
                Height = (short)(rooms.Count == 0 ? 0 : rooms.Max(r => r.IndexY) + 1)
            };
        }

        private RsfnPacket GenerateRoom(InstanceRoom room) => new()
        {
            MapIndexX = room.IndexX,
            MapIndexY = room.IndexY,
            IsUnvisited = !_visited.Contains(room.Key)
        };
    }
}
