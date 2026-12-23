//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.PlayerActionLogService
{
    public interface IPlayerActionLogService
    {
        // Queues the row; the database is written by FlushAsync, so a caller never waits on it.
        void Record(PlayerComponentBundle character, PlayerAction action);

        Task FlushAsync();
    }
}
