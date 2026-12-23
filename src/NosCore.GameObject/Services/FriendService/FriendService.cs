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
            var accounts = await pubSubHub.GetWorldSubscribersAsync(channelHub);
            var character = accounts.FirstOrDefault(s => s.ConnectedCharacter?.Id == characterId);
            var targetCharacter = accounts.FirstOrDefault(s => s.ConnectedCharacter?.Id == secondCharacterId);

            using var _ = await RelationLock.Instance.AcquireAsync();
            var friendRequest = friendRequestRegistry.GetRequestsForCharacter(character?.ConnectedCharacter?.Id ?? 0)
                .Where(s => s.Value.ReceiverId == character?.ConnectedCharacter?.Id &&
                           s.Value.SenderId == targetCharacter?.ConnectedCharacter?.Id).ToList();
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

                if (character.ConnectedCharacter?.FriendRequestBlocked == true ||
                    targetCharacter.ConnectedCharacter?.FriendRequestBlocked == true)
                {
                    return LanguageKey.FRIEND_REQUEST_BLOCKED;
                }

                if (!friendRequest.Any())
                {
                    var alreadyRequested = friendRequestRegistry.GetRequestsForCharacter(characterId)
                        .Any(s => s.Value.SenderId == characterId && s.Value.ReceiverId == secondCharacterId);
                    if (!alreadyRequested)
                    {
                        friendRequestRegistry.RegisterRequest(Guid.NewGuid(), characterId, secondCharacterId);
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

                        var data = new CharacterRelationDto
                        {
                            CharacterId = characterId,
                            RelatedCharacterId = secondCharacterId,
                            RelationType = CharacterRelationType.Friend
                        };

                        await characterRelationDao.TryInsertOrUpdateAsync(data).OrThrowAsync();
                        var data2 = new CharacterRelationDto
                        {
                            CharacterId = secondCharacterId,
                            RelatedCharacterId = characterId,
                            RelationType = CharacterRelationType.Friend
                        };

                        await characterRelationDao.TryInsertOrUpdateAsync(data2).OrThrowAsync();
                        DropRequestsBetween(characterId, secondCharacterId);
                        return LanguageKey.FRIEND_ADDED;
                    default:
                        logger.LogError(logLanguage[LogLanguageKey.INVITETYPE_UNKNOWN]);
                        friendRequestRegistry.UnregisterRequest(friendRequest.First().Key);
                        throw new ArgumentException();
                }
            }

            // One of the two left the world: the request they shared can no longer be answered.
            DropRequestsBetween(characterId, secondCharacterId);
            return LanguageKey.USER_NOT_CONNECTED;
        }

        private void DropRequestsBetween(long characterId, long secondCharacterId)
        {
            foreach (var request in friendRequestRegistry.GetRequestsForCharacter(characterId)
                .Where(s => s.Value == (secondCharacterId, characterId) || s.Value == (characterId, secondCharacterId)).ToList())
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
                if (await characterRelationDao.TryInsertOrUpdateAsync(relation) == null)
                {
                    return false;
                }
            }

            return true;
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
            if (await characterRelationDao.TryDeleteAsync(relation.CharacterRelationId) == null)
            {
                return null;
            }

            if (mirror != null)
            {
                await characterRelationDao.TryDeleteAsync(mirror.CharacterRelationId).OrThrowAsync();
            }

            return relation.RelatedCharacterId;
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
            if (await characterRelationDao.TryDeleteAsync(rel.CharacterRelationId) == null)
            {
                return false;
            }

            await characterRelationDao.TryDeleteAsync(rel2.CharacterRelationId).OrThrowAsync();
            return true;
        }
    }
}
