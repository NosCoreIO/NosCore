//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.FriendService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;

public class FriendNotificationDisconnectHandler(IFriendStatusService friendStatus) : ISessionDisconnectHandler
{
    // After the save, which must not wait for a master that does not answer, and before the player leaves the map.
    public int Order => 25;

    public Task HandleDisconnectAsync(ClientSession session) =>
        // A character handed to another channel is still online, and says so from there.
        !session.HasSelectedCharacter || session.IsHandedOver
            ? Task.CompletedTask
            : friendStatus.NotifyFriendsAsync(session.Character, false);
}
