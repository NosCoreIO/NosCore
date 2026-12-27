//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Packets.ClientPackets.Relations;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Core.I18N;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.FriendService
{
    public interface IFriendRequestService
    {
        Task InviteAsync(ClientSession session, string characterName);

        Task RequestAsync(ClientSession session, FinsPacket finsPacket);

        Task DeleteAsync(ClientSession session, long characterId);
    }

    public class FriendRequestService(IFriendHub friendHttpClient, IFriendListService friendList,
            IPubSubHub pubSubHub, ISessionRegistry sessionRegistry, IClock clock,
            IGameLanguageLocalizer gameLanguageLocalizer)
        : IFriendRequestService
    {
        public async Task DeleteAsync(ClientSession session, long characterId)
        {
            var list = await friendHttpClient.GetFriendsAsync(session.Character.VisualId);
            var relation = list.FirstOrDefault(s => s.CharacterId == characterId);
            if (relation?.RelationType == CharacterRelationType.Spouse)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CantDeleteSpouse));
                return;
            }

            if (relation == null)
            {
                await session.SendPacketAsync(new InfoPacket
                {
                    Message = gameLanguageLocalizer[LanguageKey.NOT_IN_FRIENDLIST, session.Account.Language]
                });
                return;
            }

            await friendHttpClient.DeleteAsync(relation.CharacterRelationId);
            if (sessionRegistry.TryGetCharacter(s => s.VisualId == characterId, out var target))
            {
                await friendList.RefreshAsync(target);
            }
            else
            {
                await pubSubHub.AnnounceAsync(new RelationsChangedData { CharacterId = characterId });
            }

            await friendList.RefreshAsync(session.Character);
        }

        public Task InviteAsync(ClientSession session, string characterName)
        {
            if (!sessionRegistry.TryGetCharacterNamed(characterName, session.Account.Language, out var target))
            {
                return session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.UnknownCharacter));
            }

            return RequestAsync(session, new FinsPacket
            {
                CharacterId = target.VisualId,
                Type = FinsPacketType.Requested
            });
        }

        public async Task RequestAsync(ClientSession session, FinsPacket finsPacket)
        {
            if (!sessionRegistry.TryGetCharacter(s => s.VisualId == finsPacket.CharacterId, out var targetCharacter))
            {
                await TellGoneAsync(session, finsPacket.Type);
                return;
            }

            var result = await friendHttpClient.AddFriendAsync(new FriendShipRequest
            { CharacterId = session.Character.CharacterId, FinsPacket = finsPacket });

            switch (result)
            {
                case LanguageKey.FRIENDLIST_FULL:
                    await session.Character.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.MaxFriendReachedAdd));
                    break;

                // The one who asked filled their list before the answer came.
                case LanguageKey.FRIENDLIST_FULL_FOR_TARGET:
                    await targetCharacter.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.MaxFriendReached));
                    break;

                case LanguageKey.BLACKLIST_BLOCKED:
                    await session.Character.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.AlreadyBlacklisted));
                    break;

                case LanguageKey.ALREADY_FRIEND:
                    await session.Character.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.RegisteredAsFriend));
                    break;

                case LanguageKey.FRIEND_REQUEST_BLOCKED:
                    await session.Character.SendPacketAsync(I18NPackets.Infoi2(Game18NConstString.HAsFriendRequestBlocked, 1, targetCharacter.Name));
                    break;

                case LanguageKey.FRIEND_REQUEST_SENT:
                    if (!await session.Character.TryStartInviteAsync(InviteType.Friend, targetCharacter.VisualId, clock))
                    {
                        break;
                    }

                    await targetCharacter.SendPacketAsync(new Dlgi2Packet
                    {
                        Question = Game18NConstString.AskBecomeFriend,
                        ArgumentType = 1,
                        Game18NArguments = { session.Character.Name },
                        YesPacket = new FinsPacket
                        { Type = FinsPacketType.Accepted, CharacterId = session.Character.VisualId },
                        NoPacket = new FinsPacket
                        { Type = FinsPacketType.Rejected, CharacterId = session.Character.VisualId }
                    });
                    break;

                case LanguageKey.FRIEND_ADDED:
                    // The refreshed list comes first, then the confirmation.
                    await friendList.RefreshAsync(targetCharacter);
                    await targetCharacter.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.Registered));
                    await friendList.RefreshAsync(session.Character);
                    await session.Character.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.Registered));
                    break;

                case LanguageKey.FRIEND_REJECTED:
                    await targetCharacter.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.YouAreBlocked));
                    break;

                // The other character left the world before the answer reached the friend service.
                case LanguageKey.USER_NOT_CONNECTED:
                case LanguageKey.FRIEND_REQUEST_ANSWERED:
                    await TellGoneAsync(session, finsPacket.Type);
                    break;

                default:
                    throw new ArgumentException();
            }
        }

        // The player asked about, or the request answered, is no longer there.
        private static Task TellGoneAsync(ClientSession session, FinsPacketType type)
        {
            switch (type)
            {
                case FinsPacketType.Requested:
                    return session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.PlayerIsNotLoggedIn));

                case FinsPacketType.Accepted:
                    return session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.YouCanNoLongerAccept));

                default:
                    RequestInProgress.Settle();
                    return Task.CompletedTask;
            }
        }
    }
}
