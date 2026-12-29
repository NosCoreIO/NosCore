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
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Services.ScriptedInstanceService;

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
            IGameLanguageLocalizer gameLanguageLocalizer, ISessionRegistry sessionRegistry, IPenaltyService penaltyService,
            IScriptedInstanceService scriptedInstanceService)
        : IChatService
    {
        private const char TimeSpaceChatMark = '!';

        public async Task SayAsync(ClientSession session, string? message)
        {
            var character = session.Character;
            if (await penaltyService.RefuseMutedSpeakerAsync(session))
            {
                await character.MapInstance.SendPacketAsync(
                    character.GenerateSayi(SayColorType.BubbleOnly, Game18NConstString.IAmUnderPenalty));
                return;
            }

            if (message?.StartsWith(TimeSpaceChatMark) == true)
            {
                await SayInTimeSpaceAsync(session, message[1..]);
                return;
            }

            var deaf = await blacklistCache.GetChannelsBlockingAsync(sessionRegistry,
                character.MapInstance.MapInstanceId, character.CharacterId);
            deaf.Add(session.ConnectedChannel.Id);
            if (character.TalentArenaTeam is { } team)
            {
                deaf.UnionWith(sessionRegistry.GetClientSessionsByMapInstance(character.MapInstance.MapInstanceId)
                    .WherePlayer(p => p.TalentArenaTeam != team)
                    .Select(s => s.Channel?.Id).OfType<string>());
            }

            await character.MapInstance.SendPacketAsync(character.GenerateSay(new SayPacket
            {
                Message = ChatLine.Clip(message),
                Type = SayColorType.Default
            }), new EveryoneExcept(deaf));
        }

        private async Task SayInTimeSpaceAsync(ClientSession session, string text)
        {
            var character = session.Character;
            if (scriptedInstanceService.GetRun(character.MapInstance.MapInstanceId) is not { Host: TimeSpaceRunHost } run)
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.YouMustBeInTimeSpaceToTimeSpaceChat));
                return;
            }

            var line = new SayPacket
            {
                VisualType = VisualType.Player,
                VisualId = -1,
                Type = SayColorType.LightYellow,
                Message = $"{character.Name}> {ChatLine.Clip(text)}"
            };
            var speaker = character.CharacterId;
            await run.Players().ForEachPlayerAsync(async (_, player) =>
            {
                var blocked = await blacklistCache.GetBlacklistedAsync(player.CharacterId);
                if (blocked.All(b => b.CharacterId != speaker))
                {
                    await player.SendPacketAsync(line);
                }
            });
        }

        public async Task WhisperAsync(ClientSession session, string? text)
        {
            if (text is not { } whisper || await penaltyService.RefuseMutedSpeakerAsync(session))
            {
                return;
            }

            var messageData = whisper.Split(' ');
            var isGameMaster = messageData.Length > 1 && messageData[0] == "GM";
            var receiverName = messageData[isGameMaster ? 1 : 0];
            var body = string.Join(' ', messageData.Skip(isGameMaster ? 2 : 1));
            var message = ChatLine.Clip(body);

            var echo = session.Character.GenerateSpk(new SpeakPacket
            {
                SpeakType = SpeakType.Player,
                Message = message
            });

            var receiver = await subscriberCache.FindNamedAsync(receiverName, session.Account.Language);

            if (receiver?.ConnectedCharacter is not { } addressee)
            {
                await session.SendPacketsAsync([echo, I18NPackets.Infoi2(Game18NConstString.IsNotPlaying, 1, receiverName)]);
                return;
            }

            if (addressee.Id == session.Character.VisualId)
            {
                await session.SendPacketAsync(echo);
                return;
            }

            if (await blacklistCache.IsBlacklistedEitherWayAsync(session.Character.VisualId, addressee.Id))
            {
                await session.SendPacketsAsync([echo, I18NPackets.Infoi(Game18NConstString.AlreadyBlacklisted)]);
                return;
            }

            if (addressee.WhisperBlocked)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ThisPersonRefuseWhisper));
                return;
            }

            await session.SendPacketAsync(echo);
            var speakPacket = session.Character.GenerateSpk(new SpeakPacket
            {
                SpeakType = session.Account.Authority >= AuthorityType.GameMaster ? SpeakType.GameMaster
                    : SpeakType.Player,
                Message = message
            });

            if (!sessionRegistry.TryGetCharacter(s => s.Name == addressee.Name, out _))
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
                ReceiverCharacter = new Character { Name = addressee.Name },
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
                logger.LogWarning(logLanguage[LogLanguageKey.USER_IS_NOT_A_FRIEND]);
                await session.SendPacketAsync(new InfoPacket
                {
                    Message = gameLanguageLocalizer[LanguageKey.NOT_IN_FRIENDLIST, session.Account.Language]
                });
                return;
            }

            var message = ChatLine.Clip(text).Trim();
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
