//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Map;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MateService;
using NosCore.Instances.Abstractions;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    // Portals between rooms, the exit and the way out, and moving players around.
    public partial class ScriptedInstanceRun
    {
        private int _nextPortalId;

        public void SpawnPortal(int fromRoom, Spot at, int toRoom, Spot arrival, bool locked = true)
        {
            var from = _rooms[fromRoom];
            var to = _rooms[toRoom];
            var portal = new Portal
            {
                PortalId = ++_nextPortalId,
                SourceMapId = from.Map.MapId,
                SourceX = at.X,
                SourceY = at.Y,
                SourceMapInstanceId = from.MapInstanceId,
                DestinationMapId = to.Map.MapId,
                DestinationX = arrival.X,
                DestinationY = arrival.Y,
                DestinationMapInstanceId = to.MapInstanceId,
                Type = locked ? PortalType.Closed : PortalType.Open
            };
            _pending.Add(() => OnRoom(from, () =>
            {
                from.Portals.Add(portal);
                return from.SendPacketAsync(portal.GenerateGp());
            }));
        }

        public void SpawnTeamPortal(int room, Spot at, Spot arrival)
        {
            var mapInstance = _rooms[room];
            var portal = new Portal
            {
                PortalId = ++_nextPortalId,
                SourceMapId = mapInstance.Map.MapId,
                SourceX = at.X,
                SourceY = at.Y,
                SourceMapInstanceId = mapInstance.MapInstanceId,
                DestinationMapId = mapInstance.Map.MapId,
                DestinationX = arrival.X,
                DestinationY = arrival.Y,
                DestinationMapInstanceId = mapInstance.MapInstanceId,
                Type = PortalType.Raid
            };
            _pending.Add(() => OnRoom(mapInstance, () =>
            {
                mapInstance.Portals.Add(portal);
                return mapInstance.SendPacketAsync(portal.GenerateGp());
            }));
        }

        // Runs on the room's own executor, from the packet of the player who stepped on the portal.
        public async Task<bool> CarryRoomAsync(PlayerComponentBundle player)
        {
            var room = player.MapInstance;
            if (RoomOf(room.MapInstanceId) == null || EndState != null
                || room.Portals.FirstOrDefault(s => s.Type == PortalType.Raid
                    && s.DestinationMapInstanceId == room.MapInstanceId
                    && Math.Max(Math.Abs(s.SourceX - player.PositionX), Math.Abs(s.SourceY - player.PositionY)) <= 2) is not { } portal)
            {
                return false;
            }

            foreach (var carried in PlayersOf(room).ToList())
            {
                await carried.TeleportAsync(portal.DestinationX, portal.DestinationY);
                foreach (var mate in carried.Mates.Values.Where(m => m.IsTeamMember))
                {
                    if (mate.Entity is { } entity && entity.MapInstance == room)
                    {
                        await entity.TeleportAsync(portal.DestinationX, portal.DestinationY);
                    }
                }
            }

            return true;
        }

        public void UnlockPortal(int fromRoom, int toRoom)
        {
            var from = _rooms[fromRoom];
            var to = _rooms[toRoom].MapInstanceId;
            _pending.Add(() => OnRoom(from, async () =>
            {
                foreach (var portal in from.Portals.Where(s => s.DestinationMapInstanceId == to && s.Type != PortalType.Open).ToList())
                {
                    await from.SendPacketAsync(portal.GenerateRemovalGp());
                    portal.Type = PortalType.Open;
                    await from.SendPacketAsync(portal.GenerateGp());
                }
            }));
        }

        public void LockPortal(int fromRoom, int toRoom)
        {
            var from = _rooms[fromRoom];
            var to = _rooms[toRoom].MapInstanceId;
            _pending.Add(() => OnRoom(from, async () =>
            {
                foreach (var portal in from.Portals.Where(s => s.DestinationMapInstanceId == to && s.Type == PortalType.Open).ToList())
                {
                    await from.SendPacketAsync(portal.GenerateRemovalGp());
                    portal.Type = PortalType.Closed;
                    await from.SendPacketAsync(portal.GenerateGp());
                }
            }));
        }

        public bool IsPortalOpen(int fromRoom, int toRoom)
        {
            var to = _rooms[toRoom].MapInstanceId;
            return _rooms[fromRoom].Portals.Any(s => s.DestinationMapInstanceId == to && s.Type == PortalType.Open);
        }

        public void SpawnExit(int room, Spot at, bool locked = true)
        {
            _hasExit = true;
            var mapInstance = _rooms[room];
            var portal = new Portal
            {
                PortalId = ++_nextPortalId,
                SourceMapId = mapInstance.Map.MapId,
                SourceX = at.X,
                SourceY = at.Y,
                SourceMapInstanceId = mapInstance.MapInstanceId,
                DestinationMapId = mapInstance.Map.MapId,
                Type = locked ? PortalType.TsEndClosed : PortalType.TsEnd
            };
            _pending.Add(() => OnRoom(mapInstance, () =>
            {
                mapInstance.Portals.Add(portal);
                return mapInstance.SendPacketAsync(portal.GenerateGp());
            }));
        }

        public void UnlockExit(int room)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, async () =>
            {
                foreach (var portal in mapInstance.Portals.Where(s => s.Type == PortalType.TsEndClosed).ToList())
                {
                    await mapInstance.SendPacketAsync(portal.GenerateRemovalGp());
                    portal.Type = PortalType.TsEnd;
                    await mapInstance.SendPacketAsync(portal.GenerateGp());
                }
            }));
        }

        // The way home is drawn as a plain portal to map 4998, which is no map of the client.
        public const short WayOutMapId = 4998;

        public void SpawnWayOut(int room, Spot at)
        {
            var mapInstance = _rooms[room];
            var portal = new Portal
            {
                PortalId = ++_nextPortalId,
                SourceMapId = mapInstance.Map.MapId,
                SourceX = at.X,
                SourceY = at.Y,
                SourceMapInstanceId = mapInstance.MapInstanceId,
                DestinationMapId = WayOutMapId,
                Type = PortalType.TsNormal
            };
            _pending.Add(() => OnRoom(mapInstance, () =>
            {
                mapInstance.Portals.Add(portal);
                return mapInstance.SendPacketAsync(portal.GenerateGp());
            }));
        }

        public static bool IsWayOut(Portal portal) =>
            portal is { Type: PortalType.TsNormal, DestinationMapId: WayOutMapId } && portal.DestinationMapInstanceId == default;

        // Sends a player who stepped into the way home back to where they came from.
        public Task LeaveAsync(ClientSession session) => _host.ReturnAsync(session);

        public void Teleport(int room, Spot from, short radius, Spot to)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, async () =>
            {
                foreach (var player in PlayersOf(mapInstance)
                    .Where(p => Math.Max(Math.Abs(p.PositionX - from.X), Math.Abs(p.PositionY - from.Y)) <= radius).ToList())
                {
                    await player.TeleportAsync(to.X, to.Y);
                    var mates = player.Mates.Values.Where(m => m.IsTeamMember && m.Entity is { } entity && entity.MapInstance == mapInstance);
                    foreach (var (mate, mateX, mateY) in MatePlacement.Arrange(to.X, to.Y, mapInstance.Map, mates.ToList()))
                    {
                        if (mate.Entity is { } entity)
                        {
                            await entity.TeleportAsync(mateX, mateY);
                        }
                    }
                }
            }));
        }

        public void TeleportRandomPlayers(int room, short count, Spot to, Game18NConstString? says = null)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, async () =>
            {
                var standing = PlayersOf(mapInstance).Where(p => p.IsAlive).ToList();
                for (var picked = 0; picked < count && standing.Count > 0; picked++)
                {
                    var player = standing[_random.Next(0, standing.Count)];
                    standing.Remove(player);
                    await player.TeleportAsync(to.X, to.Y);
                    if (says is { } line)
                    {
                        await mapInstance.SendPacketAsync(player.GenerateSayi(SayColorType.Default, line));
                    }
                }
            }));
        }
    }
}
