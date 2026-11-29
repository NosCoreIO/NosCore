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

    // Upserts the character's Respawn row for the MapType group to (mapId, x, y).
    // Returns false, and saves nothing, when the map has no RespawnMapTypeId.
    bool SetRespawnPoint(PlayerComponentBundle character, short mapId, short x, short y);

    // The point of return saved on a map of the same MapType group, or null if none was saved.
    (short MapId, short X, short Y)? GetReturnPoint(PlayerComponentBundle character, short mapId);

    // Upserts the character's point of return for the map's MapType group (Act 1 when it has none).
    void SetReturnPoint(PlayerComponentBundle character, short mapId, short x, short y);
}
