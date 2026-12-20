//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Relations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.FriendService
{
    public interface IFriendStatusService
    {
        /// <summary>
        /// Tells each friend, on whichever channel they are, that the character came online or left
        /// </summary>
        Task NotifyFriendsAsync(PlayerComponentBundle player, bool isConnected);
    }

    public sealed class FriendStatusService(IFriendHub friendHub, IPubSubHub pubSubHub, ISerializer serializer)
        : IFriendStatusService
    {
        public async Task NotifyFriendsAsync(PlayerComponentBundle player, bool isConnected)
        {
            var friends = await friendHub.GetFriendsAsync(player.VisualId);
            var sender = new Data.WebApi.Character { Id = player.VisualId, Name = player.Name };
            // Each packet is posted on its own: one post carries a single line to the receiver.
            var posts = friends.SelectMany(friend => StatusPackets(player, friend.CharacterId, isConnected)
                    .Select(packet => (IMessage)new PostedPacket
                    {
                        Packet = serializer.Serialize(new[] { packet }),
                        ReceiverType = ReceiverType.OnlySomeone,
                        SenderCharacter = sender,
                        ReceiverCharacter = new Data.WebApi.Character { Id = friend.CharacterId, Name = friend.CharacterName }
                    }))
                .ToList();
            if (posts.Count > 0)
            {
                await pubSubHub.SendMessagesAsync(posts);
            }
        }

        private static IEnumerable<IPacket> StatusPackets(PlayerComponentBundle player, long friendId, bool isConnected)
        {
            if (isConnected)
            {
                yield return new Sayi2Packet
                {
                    VisualType = VisualType.Player,
                    VisualId = friendId,
                    Type = SayColorType.Yellow,
                    Message = Game18NConstString.IsOnline,
                    ArgumentType = 1,
                    Game18NArguments = { player.Name }
                };
            }

            yield return new FinfoPacket
            {
                FriendList = new List<FinfoSubPackets?>
                {
                    new()
                    {
                        CharacterId = player.VisualId,
                        IsConnected = isConnected,
                        CharacterName = player.Name
                    }
                }
            };
        }
    }
}
