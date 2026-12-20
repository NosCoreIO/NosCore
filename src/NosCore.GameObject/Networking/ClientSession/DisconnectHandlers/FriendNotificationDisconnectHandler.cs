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
    public Task HandleDisconnectAsync(ClientSession session) =>
        // A character handed to another channel is still online, and says so from there.
        !session.HasSelectedCharacter || session.IsHandedOver
            ? Task.CompletedTask
            : friendStatus.NotifyFriendsAsync(session.Character, false);
}
