//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using System.Threading.Tasks;

namespace NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;

public class FamilyNotificationDisconnectHandler(IPubSubHub pubSubHub) : ISessionDisconnectHandler
{
    // After the save, which must not wait for a master that does not answer, and before the player leaves the map.
    public int Order => 25;

    public Task HandleDisconnectAsync(ClientSession session)
    {
        if (!session.HasSelectedCharacter || session.IsHandedOver || session.Character.Family is not { } family)
        {
            return Task.CompletedTask;
        }

        return pubSubHub.AnnounceAsync(new FamilyMemberConnectionData
        {
            FamilyId = family.FamilyId,
            CharacterId = session.Character.CharacterId,
            IsConnected = false
        });
    }
}
