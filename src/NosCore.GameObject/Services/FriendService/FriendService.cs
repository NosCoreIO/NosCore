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

            var friendRequest = friendRequestRegistry.GetRequestsForCharacter(character?.ConnectedCharacter?.Id ?? 0)
                .Where(s => s.Value.ReceiverId == character?.ConnectedCharacter?.Id &&
                           s.Value.SenderId == targetCharacter?.ConnectedCharacter?.Id).ToList();
            if ((character != null) && (targetCharacter != null))
            {
                if (character.ChannelId != targetCharacter.ChannelId)
                {
                    throw new ArgumentException();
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
                        friendRequestRegistry.UnregisterRequest(friendRequest.First().Key);
                        return LanguageKey.FRIEND_ADDED;
                    case FinsPacketType.Rejected:
                        friendRequestRegistry.UnregisterRequest(friendRequest.First().Key);
                        return LanguageKey.FRIEND_REJECTED;
                    default:
                        logger.LogError(logLanguage[LogLanguageKey.INVITETYPE_UNKNOWN]);
                        friendRequestRegistry.UnregisterRequest(friendRequest.First().Key);
                        throw new ArgumentException();
                }
            }

            // One of the two left the world: the request they shared can no longer be answered.
            foreach (var stale in friendRequestRegistry.GetRequestsForCharacter(characterId)
                .Where(s => (s.Value.SenderId, s.Value.ReceiverId) == (secondCharacterId, characterId)
                    || (s.Value.SenderId, s.Value.ReceiverId) == (characterId, secondCharacterId)).ToList())
            {
                friendRequestRegistry.UnregisterRequest(stale.Key);
            }

            return LanguageKey.USER_NOT_CONNECTED;
        }

        public async Task<List<CharacterRelationStatus>> GetFriendsAsync(long id)
        {
            var list = await characterRelationDao.Where(s => (s.CharacterId == id) && (s.RelationType != CharacterRelationType.Blocked)).ToListAsync();
            return await pubSubHub.GetRelationStatusesAsync(channelHub, characterDao, list);
        }

        public async Task<bool> MarryAsync(long characterId, long spouseId)
        {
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
