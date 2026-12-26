//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Ecs.Components;

public readonly record struct HomeCell(short MapId, short X, short Y);

// Inside an instance, EnteredFrom is the open-world cell it sends the player back to; on the open world it is stale,
// so read PlayerComponentBundle.Home. HeadedTo is set while the player is handed to another channel.
public record struct WayHomeComponent(HomeCell EnteredFrom, HomeCell? HeadedTo);
