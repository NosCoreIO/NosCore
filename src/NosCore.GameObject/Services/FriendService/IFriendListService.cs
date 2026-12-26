//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.FriendService;

public interface IFriendListService
{
    /// <summary>Reads the player's friends again and shows them the list, now that it may have changed.</summary>
    Task RefreshAsync(PlayerComponentBundle player);

    /// <summary>The same for a caller that has just read who is online, for many players.</summary>
    Task RefreshAsync(PlayerComponentBundle player, IReadOnlySet<long> online);
}
