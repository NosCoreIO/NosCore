//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

// After the relation list, so a member who is also a friend is announced as a friend first.
public sealed class FamilyPresenceStep(IPubSubHub pubSubHub) : IWorldEntryStep
{
    public int Order => 1750;

    public Task SendAsync(ClientSession session)
    {
        var character = session.Character;
        if (character.Family is not { } family)
        {
            return Task.CompletedTask;
        }

        return pubSubHub.SendMessageAsync(new FamilyMemberConnectionData
        {
            FamilyId = family.FamilyId,
            CharacterId = character.CharacterId,
            IsConnected = true,
            Name = character.Name,
            Rank = character.FamilyRank()
        });
    }
}
