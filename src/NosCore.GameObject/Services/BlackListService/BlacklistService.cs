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
using NosCore.GameObject.Services.FriendService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;


namespace NosCore.GameObject.Services.BlackListService
{
    public class BlacklistService(IPubSubHub pubSubHub, IChannelHub channelHub,
            IDao<CharacterRelationDto, Guid> characterRelationDao, IDao<CharacterDto, long> characterDao,
            IDao<FamilyCharacterDto, long> familyCharacterDao)
        : IBlacklistService
    {
        private const int MaxBlacklisted = 50;

        public async Task<LanguageKey> BlacklistPlayerAsync(long characterId, long secondCharacterId)
        {
            using var _ = await RelationLock.Instance.AcquireAsync();
            if (characterId == secondCharacterId
                || await characterDao.Where(s => s.CharacterId == secondCharacterId).AnyAsync() != true)
            {
                return LanguageKey.USER_NOT_CONNECTED;
            }

            var relations = (await characterRelationDao.Where(s => s.CharacterId == characterId).ToListAsync())
                .ToList();
            if (relations.Any(s =>
                (s.RelatedCharacterId == secondCharacterId) &&
                (s.RelationType != CharacterRelationType.Blocked)))
            {
                return LanguageKey.CANT_BLOCK_FRIEND;
            }

            if (await SameFamilyAsync(characterId, secondCharacterId))
            {
                return LanguageKey.CANT_BLOCK_FAMILY_MEMBER;
            }

            if (relations.Any(s =>
                (s.RelatedCharacterId == secondCharacterId) &&
                (s.RelationType == CharacterRelationType.Blocked)))
            {
                return LanguageKey.ALREADY_BLACKLISTED;
            }

            if (relations.Count(s => s.RelationType == CharacterRelationType.Blocked) >= MaxBlacklisted)
            {
                return LanguageKey.BLACKLIST_FULL;
            }

            var data = new CharacterRelationDto
            {
                CharacterId = characterId,
                RelatedCharacterId = secondCharacterId,
                RelationType = CharacterRelationType.Blocked
            };

            await characterRelationDao.TryInsertOrUpdateAsync(data).OrThrowAsync();
            return LanguageKey.BLACKLIST_ADDED;

        }

        private async Task<bool> SameFamilyAsync(long characterId, long secondCharacterId)
        {
            var families = (await familyCharacterDao.Where(s => s.CharacterId == characterId || s.CharacterId == secondCharacterId).ToListAsync())
                .Select(s => s.FamilyId).ToList();
            return families.Count == 2 && families[0] == families[1];
        }

        public async Task<List<CharacterRelationStatus>> GetBlacklistedListAsync(long id)
        {
            var list = await characterRelationDao.Where(s => (s.CharacterId == id) && (s.RelationType == CharacterRelationType.Blocked)).ToListAsync();
            var statuses = await pubSubHub.GetRelationStatusesAsync(channelHub, characterDao, list);
            statuses.ForEach(s => s.CharacterName ??= string.Empty);
            return statuses;
        }

        public async Task<bool> UnblacklistAsync(Guid id)
        {
            var rel = await characterRelationDao.FirstOrDefaultAsync(s =>
                (s.CharacterRelationId == id) && (s.RelationType == CharacterRelationType.Blocked));
            if (rel == null)
            {
                return false;
            }
            return await characterRelationDao.TryDeleteAsync(rel.CharacterRelationId) != null;
        }
    }
}
