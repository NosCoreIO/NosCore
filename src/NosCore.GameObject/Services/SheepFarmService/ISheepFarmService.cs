//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.SheepFarmService
{
    public interface ISheepFarmService
    {
        bool IsRunning { get; }

        // False when a raid is already running on this channel.
        bool TryStart(bool withCountdown);

        Task SignUpAsync(ClientSession session);

        Task CancelAsync(ClientSession session);

        // A player in the raid tries to catch a sheep or another player.
        Task CatchAsync(ClientSession session, VisualType targetType, long targetId);

        // A player who falls in the raid to anything but a catch waits the same time to stand up.
        Task PlayerDownAsync(PlayerComponentBundle player);
    }
}
