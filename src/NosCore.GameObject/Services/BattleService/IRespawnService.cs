//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.BattleService;

public interface IRespawnService
{
    // The MapType.RespawnMapTypeId for the given MapId, or null if the map isn't tied
    // to a respawn group. Saved respawns are keyed by this value per character so a
    // save-point NPC in Act 5 doesn't overwrite the Act 1 save.
    RespawnType? ResolveRespawnMapTypeId(short mapId);

    // Where a fallen character is sent back to: their faction's citadel on Act 4, otherwise the
    // map's respawn group.
    RespawnType? ResolveRevivalMapTypeId(PlayerComponentBundle character);

    // The (mapId, x, y) the character should respawn at for the given MapType group.
    // Falls back to the RespawnMapType catalog default (Nosville for Act 1).
    (short MapId, short X, short Y) GetRespawnLocation(PlayerComponentBundle character, RespawnType? respawnMapTypeId);

    // A cell around the catalog default of the MapType group, ignoring any saved point.
    (short MapId, short X, short Y) GetDefaultLocation(RespawnType respawnMapTypeId);

    // A cell a player may stand on around the heart of a town, where a revival, a wing or a free trip leads.
    (short MapId, short X, short Y) GetCellAround(short mapId, short baseX, short baseY);

    // Upserts the character's Respawn row for the MapType group to (mapId, x, y).
    // Returns false, and saves nothing, when the map has no RespawnMapTypeId.
    bool SetRespawnPoint(PlayerComponentBundle character, short mapId, short x, short y);

    // The point of return, when it lies in the given map's MapType group; null when there is none or
    // it lies in another group.
    (short MapId, short X, short Y)? GetReturnPoint(PlayerComponentBundle character, short mapId);

    // Whether the character holds a point of return at all, in any group.
    bool HasReturnPoint(PlayerComponentBundle character);

    // Replaces the character's one point of return, whatever group it was in, with (mapId, x, y).
    void SetReturnPoint(PlayerComponentBundle character, short mapId, short x, short y);
}
