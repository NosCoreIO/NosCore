//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.GameObject.Mapping;
using NodaTime;
using NosCore.Algorithm.FamilyUpgradeService;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.InterChannelCommunication.Hubs.FamilyHub;
using NosCore.GameObject.Services.BattleService;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Services.FamilyService
{
    // Reads come straight from the database. Writes go to the master, the only writer of family rows.
    public class FamilyService(IDao<FamilyDto, long> familyDao,
        IDao<FamilyCharacterDto, long> familyCharacterDao,
        IDao<CharacterDto, long> characterDao, IDao<FamilyQuestProgressDto, long> familyQuestProgressDao,
        IDao<FamilyWaitDto, long> familyWaitDao,
        List<FamilyQuestDto> familyQuests, IFamilyHub familyHub, IClock clock, ICardCatalog cardCatalog,
        List<FamilyUpgradeDto> familyUpgrades, IFamilyUpgradeService capacities) : IFamilyService
    {
        public Task<Family?> GetFamilyAsync(long characterId) => MapExecutor.StepAwayAsync(() => ReadFamilyAsync(characterId));

        private async Task<Family?> ReadFamilyAsync(long characterId)
        {
            var membership = await familyCharacterDao
                .FirstOrDefaultAsync(s => s.CharacterId == characterId);
            if (membership == null)
            {
                return null;
            }

            var familyDto = await familyDao
                .FirstOrDefaultAsync(s => s.FamilyId == membership.FamilyId);
            if (familyDto == null)
            {
                return null;
            }

            var family = GameObjectMapper.ToFamily(familyDto);
            family.Members = await familyCharacterDao.Where(s => s.FamilyId == family.FamilyId).ToListAsync();
            family.LoadQuests(familyQuests, await familyQuestProgressDao.Where(s => s.FamilyId == family.FamilyId).ToListAsync(),
                clock.GetCurrentInstant());
            family.LoadBonuses(cardCatalog, familyUpgrades);
            family.LoadRewards(familyUpgrades, capacities);

            var head = family.Members.FirstOrDefault(s => s.Authority == FamilyAuthority.Head);
            if (head != null)
            {
                var headCharacter = await characterDao
                    .FirstOrDefaultAsync(s => s.CharacterId == head.CharacterId);
                family.HeadCharacterName = headCharacter?.Name ?? string.Empty;
            }

            return family;
        }

        public async Task<bool> IsNameTakenAsync(string name) =>
            await MapExecutor.StepAwayAsync(() => familyDao.FirstOrDefaultAsync(s => s.Name == name)) != null;

        public Task<long?> CreateAsync(string name, byte maxSize, long headId, IEnumerable<long> deputyIds) =>
            familyHub.CreateAsync(name, maxSize, headId, deputyIds.ToList());

        public Task<bool> DisbandAsync(Family family, long headId) => familyHub.DisbandAsync(family.FamilyId, headId);

        public Task<FamilyMemberAddition> AddMemberAsync(long familyId, long inviterId, long characterId) =>
            familyHub.AddMemberAsync(familyId, inviterId, characterId);

        public async Task<bool> IsWaitingAsync(long characterId)
        {
            var now = clock.GetCurrentInstant();
            return await MapExecutor.StepAwayAsync(() => familyWaitDao.FirstOrDefaultAsync(s => s.CharacterId == characterId && s.EndsAt > now)) != null;
        }

        public Task<bool> RemoveMemberAsync(long familyId, long actorId, long characterId) =>
            familyHub.RemoveMemberAsync(familyId, actorId, characterId);

        // Names are only unique per server, so the family's own members are searched.
        public async Task<CharacterDto?> FindMemberAsync(Family family, string name)
        {
            var ids = family.Members.Select(s => s.CharacterId).ToHashSet();
            return await MapExecutor.StepAwayAsync(() =>
                characterDao.FirstOrDefaultAsync(s => s.Name == name && s.State == CharacterState.Active && ids.Contains(s.CharacterId)));
        }

        public async Task<IReadOnlyList<CharacterDto>> GetMemberCharactersAsync(Family family)
        {
            var ids = family.Members.Select(s => s.CharacterId).ToHashSet();
            return await MapExecutor.StepAwayAsync(() => characterDao.Where(s => ids.Contains(s.CharacterId)).ToListAsync());
        }

        public async Task<FamilyAuthorityChange> ChangeAuthorityAsync(Family family, long actorId, long targetId, FamilyAuthority authority)
        {
            var check = family.CheckAuthorityChange(actorId, targetId, authority);
            if (check != FamilyAuthorityChange.Changed)
            {
                return check;
            }

            var changes = new List<FamilyMemberChange> { new(targetId) { Authority = authority } };
            if (authority == FamilyAuthority.Head)
            {
                changes.Add(new FamilyMemberChange(actorId) { Authority = FamilyAuthority.Assistant });
            }

            if (!await familyHub.ChangeAsync(family.FamilyId, actorId, null, changes))
            {
                return FamilyAuthorityChange.NotInFamily;
            }

            if (authority == FamilyAuthority.Head)
            {
                family.Members.First(s => s.CharacterId == actorId).Authority = FamilyAuthority.Assistant;
            }

            family.Members.First(s => s.CharacterId == targetId).Authority = authority;
            return FamilyAuthorityChange.Changed;
        }

        public async Task<FamilyAuthorityChange> ReplaceDeputyAsync(Family family, long actorId, long targetId, long replacedId)
        {
            var check = family.CheckAuthorityChange(actorId, replacedId, FamilyAuthority.Member);
            if (check == FamilyAuthorityChange.Changed)
            {
                check = family.CheckAuthorityChange(actorId, targetId, FamilyAuthority.Assistant);
            }

            if (check is not (FamilyAuthorityChange.Changed or FamilyAuthorityChange.TooManyAssistants))
            {
                return check;
            }

            List<FamilyMemberChange> changes =
            [
                new(replacedId) { Authority = FamilyAuthority.Member },
                new(targetId) { Authority = FamilyAuthority.Assistant }
            ];
            if (!await familyHub.ChangeAsync(family.FamilyId, actorId, null, changes))
            {
                return FamilyAuthorityChange.NotInFamily;
            }

            foreach (var change in changes)
            {
                change.ApplyTo(family.Members.First(s => s.CharacterId == change.CharacterId));
            }

            return FamilyAuthorityChange.Changed;
        }

        public Task<bool> UpdateAsync(long familyId, long actorId, FamilyChange? family, IReadOnlyList<FamilyMemberChange> members) =>
            familyHub.ChangeAsync(familyId, actorId, family, members);
    }
}
