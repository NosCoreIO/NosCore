//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;


namespace NosCore.GameObject.Services.FriendService
{
    public class FriendService(ILogger<FriendService> logger, IDao<CharacterRelationDto, Guid> characterRelationDao,
            IDao<CharacterDto, long> characterDao, IFriendRequestRegistry friendRequestRegistry,
            IPubSubHub pubSubHub, IChannelHub channelHub, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        : IFriendService
    {
        private const int MaxFriends = 50;

        public async Task<LanguageKey> AddFriendAsync(long characterId, long secondCharacterId, FinsPacketType friendsPacketType)
        {
            using var _ = await RelationLock.Instance.AcquireAsync();
            var accounts = await pubSubHub.GetWorldSubscribersAsync(channelHub);
            var character = accounts.FirstOrDefault(s => s.ConnectedCharacter?.Id == characterId);
            var targetCharacter = accounts.FirstOrDefault(s => s.ConnectedCharacter?.Id == secondCharacterId);
            friendRequestRegistry.ForgetThoseWhoLeft(accounts.Select(PartyOf).ToHashSet());
            var friendRequest = friendRequestRegistry.GetRequestsForCharacter(character?.ConnectedCharacter?.Id ?? 0)
                .Where(s => s.Value.Receiver.CharacterId == character?.ConnectedCharacter?.Id &&
                           s.Value.Sender.CharacterId == targetCharacter?.ConnectedCharacter?.Id).ToList();
            if ((character != null) && (targetCharacter != null))
            {
                if (character.ChannelId != targetCharacter.ChannelId)
                {
                    throw new ArgumentException();
                }

                // Asked twice, a player can still answer the second question after the first.
                if (friendsPacketType != FinsPacketType.Requested && friendRequest.Count == 0)
                {
                    return LanguageKey.FRIEND_REQUEST_ANSWERED;
                }

                if (friendsPacketType == FinsPacketType.Rejected)
                {
                    DropRequestsBetween(characterId, secondCharacterId);
                    return LanguageKey.FRIEND_REJECTED;
                }

                var relations = await characterRelationDao.Where(s => s.CharacterId == characterId).ToListAsync();
                if (relations.Count(s => s.RelationType == CharacterRelationType.Friend) >= MaxFriends)
                {
                    return LanguageKey.FRIENDLIST_FULL;
                }

                if (relations.Any(s =>
                    (s.RelationType == CharacterRelationType.Blocked) &&
                    (s.RelatedCharacterId == secondCharacterId)))
                {
                    return LanguageKey.BLACKLIST_BLOCKED;
                }

                if (await characterRelationDao.Where(s => (s.CharacterId == secondCharacterId) &&
                        (s.RelatedCharacterId == characterId) &&
                        (s.RelationType == CharacterRelationType.Blocked)).AnyAsync())
                {
                    return LanguageKey.BLACKLIST_BLOCKED;
                }

                if (relations.Any(s =>
                    (s.RelationType == CharacterRelationType.Friend) &&
                    (s.RelatedCharacterId == secondCharacterId)))
                {
                    DropRequestsBetween(characterId, secondCharacterId);
                    return LanguageKey.ALREADY_FRIEND;
                }

                if (!friendRequest.Any())
                {
                    if (targetCharacter.ConnectedCharacter?.FriendRequestBlocked == true)
                    {
                        return LanguageKey.FRIEND_REQUEST_BLOCKED;
                    }

                    var alreadyRequested = friendRequestRegistry.GetRequestsForCharacter(characterId)
                        .Any(s => s.Value.Sender.CharacterId == characterId && s.Value.Receiver.CharacterId == secondCharacterId);
                    if (!alreadyRequested)
                    {
                        friendRequestRegistry.RegisterRequest(Guid.NewGuid(), new FriendRequest(PartyOf(character), PartyOf(targetCharacter)));
                    }

                    return LanguageKey.FRIEND_REQUEST_SENT;
                }

                switch (friendsPacketType)
                {
                    // Asking someone who already asked you is a yes.
                    case FinsPacketType.Requested:
                    case FinsPacketType.Accepted:
                        if (await characterRelationDao.Where(s => s.CharacterId == secondCharacterId
                                && s.RelationType == CharacterRelationType.Friend).CountAsync() >= MaxFriends)
                        {
                            DropRequestsBetween(characterId, secondCharacterId);
                            return LanguageKey.FRIENDLIST_FULL_FOR_TARGET;
                        }

                        // Both sides in one write: a master that stops halfway must not leave a friend only one of them has.
                        await characterRelationDao.TryInsertOrUpdateAsync(new[]
                        {
                            NewFriend(characterId, secondCharacterId), NewFriend(secondCharacterId, characterId)
                        }).OrThrowAsync();
                        DropRequestsBetween(characterId, secondCharacterId);
                        return LanguageKey.FRIEND_ADDED;
                    default:
                        logger.LogWarning(logLanguage[LogLanguageKey.INVITETYPE_UNKNOWN]);
                        friendRequestRegistry.UnregisterRequest(friendRequest.First().Key);
                        throw new ArgumentException();
                }
            }

            logger.LogInformation(logLanguage[LogLanguageKey.FRIEND_REQUEST_PLAYER_MISSING],
                friendsPacketType, character != null, targetCharacter != null);
            return LanguageKey.USER_NOT_CONNECTED;
        }

        private static FriendRequestParty PartyOf(Subscriber player) => new(player.ConnectedCharacter?.Id ?? 0, player.Id);

        private static CharacterRelationDto NewFriend(long characterId, long friendId) => new()
        {
            CharacterRelationId = Guid.NewGuid(),
            CharacterId = characterId,
            RelatedCharacterId = friendId,
            RelationType = CharacterRelationType.Friend
        };

        private void DropRequestsBetween(long characterId, long secondCharacterId)
        {
            foreach (var request in friendRequestRegistry.GetRequestsForCharacter(characterId)
                .Where(s => s.Value.Sender.CharacterId == secondCharacterId || s.Value.Receiver.CharacterId == secondCharacterId).ToList())
            {
                friendRequestRegistry.UnregisterRequest(request.Key);
            }
        }

        public async Task<List<CharacterRelationStatus>> GetFriendsAsync(long id)
        {
            var list = await characterRelationDao.Where(s => (s.CharacterId == id) && (s.RelationType != CharacterRelationType.Blocked)).ToListAsync();
            return await pubSubHub.GetRelationStatusesAsync(channelHub, characterDao, list);
        }

        public async Task<bool> MarryAsync(long characterId, long spouseId)
        {
            using var _ = await RelationLock.Instance.AcquireAsync();
            if (characterId == spouseId
                || await characterRelationDao.Where(s => (s.CharacterId == characterId || s.CharacterId == spouseId)
                    && s.RelationType == CharacterRelationType.Spouse).AnyAsync())
            {
                return false;
            }

            var relations = (await characterRelationDao.Where(s =>
                ((s.CharacterId == characterId && s.RelatedCharacterId == spouseId)
                    || (s.CharacterId == spouseId && s.RelatedCharacterId == characterId))
                && s.RelationType == CharacterRelationType.Friend).ToListAsync());
            if (relations.Count != 2)
            {
                return false;
            }

            foreach (var relation in relations)
            {
                relation.RelationType = CharacterRelationType.Spouse;
            }

            return await characterRelationDao.TryInsertOrUpdateAsync(relations);
        }

        public async Task<long?> SeparateAsync(long characterId)
        {
            using var _ = await RelationLock.Instance.AcquireAsync();
            var relation = await characterRelationDao.FirstOrDefaultAsync(s =>
                s.CharacterId == characterId && s.RelationType == CharacterRelationType.Spouse);
            if (relation == null)
            {
                return null;
            }

            var mirror = await characterRelationDao.FirstOrDefaultAsync(s =>
                s.CharacterId == relation.RelatedCharacterId && s.RelatedCharacterId == characterId
                && s.RelationType == CharacterRelationType.Spouse);
            var ids = mirror == null
                ? new[] { relation.CharacterRelationId }
                : new[] { relation.CharacterRelationId, mirror.CharacterRelationId };
            return await characterRelationDao.TryDeleteAsync(ids) == null ? null : relation.RelatedCharacterId;
        }

        public async Task<bool> DeleteAsync(Guid id)
        {
            using var _ = await RelationLock.Instance.AcquireAsync();
            var rel = await characterRelationDao.FirstOrDefaultAsync(s =>
                (s.CharacterRelationId == id) && (s.RelationType == CharacterRelationType.Friend));
            if (rel == null)
            {
                return false;
            }
            var rel2 = await characterRelationDao.FirstOrDefaultAsync(s =>
                (s.CharacterId == rel.RelatedCharacterId) && (s.RelatedCharacterId == rel.CharacterId) &&
                (s.RelationType == CharacterRelationType.Friend));
            if (rel2 == null)
            {
                return false;
            }

            return await characterRelationDao.TryDeleteAsync(new[] { rel.CharacterRelationId, rel2.CharacterRelationId }) != null;
        }
    }
}
