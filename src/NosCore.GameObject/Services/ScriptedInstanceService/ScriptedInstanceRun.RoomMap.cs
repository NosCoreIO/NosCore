//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.TimeSpaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    // The map of rooms the client draws.
    public partial class ScriptedInstanceRun
    {
        private readonly HashSet<long> _shownRoomMap = [];

        private readonly Dictionary<long, int> _standingIn = [];

        // The room whose clear the script is answering.
        private int? _clearing;

        private bool _clearBringsMonsters;

        internal bool IsClearing(int room) => _clearing == room;

        // Every room was entered and none still holds monsters; those taken away do not matter.
        public bool EveryRoomCleared => _rooms.Keys.All(room => !IsUncleared(room));

        // A player's first room shows them every room and opens the map. A room stays open on it until it is
        // cleared, or until a player walks out of it with no monster left.
        // True when this is the player's first sight of the room map, which then still needs its window.
        private bool DrawRoomMap(ClientSession session, int room)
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

            var characterId = session.Character.CharacterId;
            var firstSight = _shownRoomMap.Add(characterId);
            var packets = new List<IPacket>();
            if (firstSight)
            {
                packets.AddRange(rooms.Select(r => GenerateRoom(r, IsUncleared(r.Key))));
            }

            if (_standingIn.TryGetValue(characterId, out var left) && left != room)
            {
                _pending.Add(() => ShowRoomAsync(left, IsUncleared(left)));
            }

            _standingIn[characterId] = room;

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

        private bool IsUncleared(int room) => !_visited.Contains(room)
            || _rooms[room].EnumerateMonsters().Any(m => m.IsAlive && !m.IsSummoned());

        private Task ShowRoomAsync(int room, bool isUncleared) =>
            _host.DrawsRoomMap && _script.Definition.Rooms.FirstOrDefault(r => r.Key == room) is { } shown
                ? BroadcastAsync(GenerateRoom(shown, isUncleared))
                : Task.CompletedTask;

        private static RsfnPacket GenerateRoom(InstanceRoom room, bool isUncleared) => new()
        {
            MapIndexX = room.IndexX,
            MapIndexY = room.IndexY,
            IsUnvisited = isUncleared
        };
    }
}
