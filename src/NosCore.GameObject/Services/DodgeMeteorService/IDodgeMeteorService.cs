//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.DodgeMeteorService
{
    public interface IDodgeMeteorService
    {
        bool IsRunning { get; }

        // False when a raid is already running on this channel.
        bool TryStart(bool withCountdown);

        Task SignUpAsync(ClientSession session);

        Task CancelAsync(ClientSession session);

        // A player in the raid has lost their last HP to something other than a meteor.
        Task PlayerDownAsync(PlayerComponentBundle player);
    }
}
