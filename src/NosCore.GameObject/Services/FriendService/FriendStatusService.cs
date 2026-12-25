//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;

namespace NosCore.GameObject.Services.FriendService
{
    public interface IFriendStatusService
    {
        /// <summary>
        /// Tells each friend, on whichever channel they are, that the character came online or left
        /// </summary>
        Task NotifyFriendsAsync(long characterId, string? characterName, bool isConnected);
    }

    public sealed class FriendStatusService(IFriendHub friendHub, IPubSubHub pubSubHub) : IFriendStatusService
    {
        public async Task NotifyFriendsAsync(long characterId, string? characterName, bool isConnected)
        {
            var friends = await friendHub.GetFriendsAsync(characterId);
            if (friends.Count == 0)
            {
                return;
            }

            await pubSubHub.AnnounceAsync(new FriendConnectionData
            {
                CharacterId = characterId,
                Name = characterName,
                IsConnected = isConnected,
                FriendIds = friends.Select(f => f.CharacterId).ToList()
            });
        }
    }
}
