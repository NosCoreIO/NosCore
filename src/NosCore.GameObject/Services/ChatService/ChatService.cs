//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Character = NosCore.Data.WebApi.Character;
using Microsoft.Extensions.Logging;
using NosCore.Core;
using NosCore.Core.I18N;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BlackListService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.GameObject.Services.SubscriberCacheService;
using NosCore.Networking;
using NosCore.Networking.SessionGroup.ChannelMatcher;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ChatService
{
    public interface IChatService
    {
        // Says the line to the map, or the penalty bubble when the speaker is muted.
        Task SayAsync(ClientSession session, string? message);

        // The text starts with the receiver's name, after "GM " when a game master writes it.
        Task WhisperAsync(ClientSession session, string? text);

        Task TalkToFriendAsync(ClientSession session, long friendId, string? text);
    }

    public class ChatService(ILogger<ChatService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            ISerializer packetSerializer, IFriendHub friendHub, IPubSubHub pubSubHub, IChannelHub channelHub,
            ISubscriberCacheService subscriberCache, IBlacklistCacheService blacklistCache, Channel channel,
            IGameLanguageLocalizer gameLanguageLocalizer, ISessionRegistry sessionRegistry, IPenaltyService penaltyService)
        : IChatService
    {
        public async Task SayAsync(ClientSession session, string? message)
        {
            var character = session.Character;
            if (await penaltyService.RefuseMutedSpeakerAsync(session))
            {
                await character.MapInstance.SendPacketAsync(
                    character.GenerateSayi(SayColorType.BubbleOnly, Game18NConstString.IAmUnderPenalty));
                return;
            }

            var deaf = await blacklistCache.GetChannelsBlockingAsync(sessionRegistry,
                character.MapInstance.MapInstanceId, character.CharacterId);
            deaf.Add(session.ConnectedChannel.Id);
            await character.MapInstance.SendPacketAsync(character.GenerateSay(new SayPacket
            {
                Message = message,
                Type = SayColorType.Default
            }), new EveryoneExcept(deaf));
        }

        public async Task WhisperAsync(ClientSession session, string? text)
        {
            if (text is not { } whisper || await penaltyService.RefuseMutedSpeakerAsync(session))
            {
                return;
            }

            var messageBuilder = new StringBuilder();

            //Todo: review this
            var messageData = whisper.Split(' ');
            var receiverName = messageData[whisper.StartsWith("GM ") ? 1 : 0];

            for (var i = messageData[0] == "GM" ? 2 : 1; i < messageData.Length; i++)
            {
                messageBuilder.Append(messageData[i]).Append(" ");
            }

            var message = new StringBuilder(messageBuilder.ToString().Length > 60
                ? messageBuilder.ToString().Substring(0, 60) : messageBuilder.ToString());

            await session.SendPacketAsync(session.Character.GenerateSpk(new SpeakPacket
            {
                SpeakType = SpeakType.Player,
                Message = message.ToString()
            }));

            var speakPacket = session.Character.GenerateSpk(new SpeakPacket
            {
                SpeakType = session.Account.Authority >= AuthorityType.GameMaster ? SpeakType.GameMaster
                    : SpeakType.Player,
                Message = message.ToString()
            });

            var receiver = await subscriberCache.FindAsync(x => x.ConnectedCharacter?.Name == receiverName);

            if (receiver == null)
            {
                await session.SendPacketAsync(I18NPackets.Infoi2(Game18NConstString.IsNotPlaying, 1, receiverName));
                return;
            }

            var receiverId = receiver.ConnectedCharacter?.Id;
            if (receiverId == session.Character.VisualId)
            {
                return;
            }

            var blacklisteds = await blacklistCache.GetBlacklistedAsync(session.Character.VisualId);
            if (receiverId != null && (blacklisteds.Any(s => s.CharacterId == receiverId)
                || (await blacklistCache.GetBlacklistedAsync(receiverId.Value)).Any(s => s.CharacterId == session.Character.VisualId)))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.AlreadyBlacklisted));
                return;
            }

            if (receiver.ConnectedCharacter?.WhisperBlocked == true)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ThisPersonRefuseWhisper));
                return;
            }

            if (!sessionRegistry.TryGetCharacter(s => s.Name == receiverName, out _))
            {
                var channels = await channelHub.GetCommunicationChannels();
                if (channels.FirstOrDefault(c => c.Host == channel.Host && c.Port == channel.Port) is { } here)
                {
                    speakPacket.Message =
                        $"{speakPacket.Message} <{gameLanguageLocalizer[LanguageKey.CHANNEL, receiver.Language]}: {channels.NumberOf(here)}>";
                }
            }

            await pubSubHub.SendMessageAsync(new PostedPacket
            {
                Packet = packetSerializer.Serialize(new[] { speakPacket }),
                ReceiverCharacter = new Character { Name = receiverName },
                SenderCharacter = new Character { Name = session.Character.Name },
                OriginWorldId = channel.ChannelId,
                ReceiverType = ReceiverType.OnlySomeone
            });
        }

        public async Task TalkToFriendAsync(ClientSession session, long friendId, string? text)
        {
            if (await penaltyService.RefuseMutedSpeakerAsync(session))
            {
                return;
            }

            var friendlist = await friendHub.GetFriendsAsync(session.Character.VisualId);

            if (friendlist.All(s => s.CharacterId != friendId))
            {
                logger.LogError(logLanguage[LogLanguageKey.USER_IS_NOT_A_FRIEND]);
                return;
            }

            var message = text ?? "";
            if (message.Length > 60)
            {
                message = message.Substring(0, 60);
            }

            message = message.Trim();
            var isHere = sessionRegistry.TryGetCharacter(s => s.VisualId == friendId, out var receiverSession);
            if (isHere && !receiverSession.IsDisconnecting)
            {
                await receiverSession.SendPacketAsync(session.Character.GenerateTalk(message));
                return;
            }

            var receiver = isHere ? null : await subscriberCache.FindAsync(x => x.ConnectedCharacter?.Id == friendId);
            if (receiver == null)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.FriendOffline));
                return;
            }

            await pubSubHub.SendMessageAsync(new PostedPacket
            {
                Packet = packetSerializer.Serialize(new[] { session.Character.GenerateTalk(message) }),
                ReceiverCharacter = new Character
                { Id = friendId, Name = receiver.ConnectedCharacter?.Name ?? "" },
                SenderCharacter = new Character
                { Name = session.Character.Name, Id = session.Character.CharacterId },
                OriginWorldId = channel.ChannelId,
                ReceiverType = ReceiverType.OnlySomeone
            });
        }
    }
}
