//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.PresenceHub;
using System.Threading.Tasks;

namespace NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;

public class PresenceDisconnectHandler(IPresenceHub presenceHub, IClock clock) : ISessionDisconnectHandler
{
    // After the save, which must not wait for anything else, and before the player leaves the map.
    public int Order => 25;

    public Task HandleDisconnectAsync(ClientSession session) =>
        // The master expects a character handed to another channel there, and tells of it when they do not come.
        !session.HasSelectedCharacter || session.IsHandedOver
            ? Task.CompletedTask
            : presenceHub.CharacterLeftAsync(new Character { Id = session.Character.CharacterId, Name = session.Character.Name },
                session.SessionId, session.Auth.Registration, Occurrence.Now(clock));
}
