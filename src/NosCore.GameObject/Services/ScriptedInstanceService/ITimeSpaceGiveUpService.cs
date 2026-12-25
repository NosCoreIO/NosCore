//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Networking.ClientSession;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    // What leaving a time-space that has started costs the one who leaves.
    public interface ITimeSpaceGiveUpService
    {
        // False when the player holds too few Seeds of Power to leave, which they are told.
        Task<bool> TakeSeedsAsync(ClientSession session);

        Task PenalizeAsync(ClientSession session);
    }
}
