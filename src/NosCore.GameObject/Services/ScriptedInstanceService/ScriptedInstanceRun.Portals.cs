//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Map;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Portals;
using NosCore.Instances.Abstractions;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    // What portals need of the run: their numbering, the exit flag, and drawing them on the room's own executor.
    public partial class ScriptedInstanceRun
    {
        private int _nextPortalId;

        internal bool HasExit
        {
            get => _hasExit;
            set => _hasExit = value;
        }

        internal int NextPortalId() => ++_nextPortalId;

        internal void AddPortalLater(MapInstance room, Portal portal) => OnRoomLater(room, () =>
        {
            room.Portals.Add(portal);
            return room.SendPacketAsync(portal.GenerateGp());
        });

        // Redraws each of the room's portals that matches with its new type.
        internal void RetypePortalsLater(MapInstance room, Func<Portal, bool> matches, PortalType type) => OnRoomLater(room, async () =>
        {
            foreach (var portal in room.Portals.Where(matches).ToList())
            {
                await room.SendPacketAsync(portal.GenerateRemovalGp());
                portal.Type = type;
                await room.SendPacketAsync(portal.GenerateGp());
                if (_host.AnnouncesDoors && type is (PortalType.Open or PortalType.TsEnd))
                {
                    await AnnounceAsync(room, Game18NConstString.ADoorHasOpened);
                }
            }
        });

        public void SpawnPortal(int fromRoom, Spot at, int toRoom, Spot arrival, bool locked = true) =>
            Do(new SpawnPortalVerb(fromRoom, at, toRoom, arrival, locked));

        public void SpawnTeamPortal(int room, Spot at, Spot arrival) => Do(new SpawnTeamPortalVerb(room, at, arrival));

        public void UnlockPortal(int fromRoom, int toRoom) => Do(new UnlockPortalVerb(fromRoom, toRoom));

        public void LockPortal(int fromRoom, int toRoom) => Do(new LockPortalVerb(fromRoom, toRoom));

        public bool IsPortalOpen(int fromRoom, int toRoom) => Ask<IsPortalOpenQuery, bool>(new IsPortalOpenQuery(fromRoom, toRoom));

        public void SpawnExit(int room, Spot at, bool locked = true) => Do(new SpawnExitVerb(room, at, locked));

        public void UnlockExit(int room) => Do(new UnlockExitVerb(room));

        public void SpawnWayOut(int room, Spot at) => Do(new SpawnWayOutVerb(room, at));

        public void Teleport(int room, Spot from, short radius, Spot to) => Do(new TeleportVerb(room, from, radius, to));

        public void TeleportRandomPlayers(int room, short count, Spot to, Game18NConstString? says = null) =>
            Do(new TeleportRandomPlayersVerb(room, count, to, says));

        public void BringEveryone(int fromRoom, int toRoom, Spot to) => Do(new BringEveryoneVerb(fromRoom, toRoom, to));

        // Runs on the room's own executor, from the packet of the player who stepped on the portal.
        public async Task<bool> CarryRoomAsync(PlayerComponentBundle player)
        {
            var room = player.MapInstance;
            if (RoomOf(room.MapInstanceId) == null || IsOver
                || room.Portals.FirstOrDefault(s => s.Type == PortalType.Raid
                    && s.DestinationMapInstanceId == room.MapInstanceId
                    && Math.Max(Math.Abs(s.SourceX - player.PositionX), Math.Abs(s.SourceY - player.PositionY)) <= 2) is not { } portal)
            {
                return false;
            }

            await PlayersOf(room).ForEachPlayerAsync(async carried =>
            {
                await carried.TeleportAsync(portal.DestinationX, portal.DestinationY);
                foreach (var mate in carried.Mates.Values.Where(m => m.IsTeamMember))
                {
                    if (mate.Entity is { } entity && entity.MapInstance == room)
                    {
                        await entity.TeleportAsync(portal.DestinationX, portal.DestinationY);
                    }
                }
            });

            return true;
        }

        // The way home is drawn as a plain portal to map 4998, which is no map of the client.
        public const short WayOutMapId = 4998;

        public static bool IsWayOut(Portal portal) =>
            portal is { Type: PortalType.TsNormal, DestinationMapId: WayOutMapId } && portal.DestinationMapInstanceId == default;

        // Sends a player who stepped into the way home back to where they came from.
        public Task LeaveAsync(ClientSession session) => _host.ReturnAsync(session);
    }
}
