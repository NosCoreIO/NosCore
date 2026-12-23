//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.PlayerRefreshService;

public interface IPlayerRefreshService
{
    /// <summary>Sends what the player just changed to everyone whose client shows it.</summary>
    Task ShowAsync(PlayerComponentBundle player, PlayerChange change);
}
