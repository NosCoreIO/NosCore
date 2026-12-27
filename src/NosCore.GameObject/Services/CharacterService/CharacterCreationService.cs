//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NosCore.Algorithm.LevelRequirementService;
using NosCore.Algorithm.SkillPointService;
using NosCore.Core.Configuration;
using NosCore.Dao.Interfaces;
using NosCore.Data.CommandPackets;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Shared.Enumerations;
using Microsoft.Extensions.Logging;
using NodaTime;
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Shared.I18N;
using FactionType = NosCore.Packets.Enumerations.FactionType;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Services.CharacterService
{
    public class CharacterCreationService(IDao<CharacterDto, long> characterDao,
            IItemGenerationService itemBuilderService,
            IDao<QuicklistEntryDto, Guid> quicklistEntryDao, IDao<IItemInstanceDto?, Guid> itemInstanceDao,
            IDao<InventoryItemInstanceDto, Guid> inventoryItemInstanceDao,
            IOptions<WorldConfiguration> worldConfiguration, IDao<CharacterSkillDto, Guid> characterSkillDao,
            IInventoryService inventoryService, ILoggerFactory loggerFactory, IDaoTransactionScope daoTransactionScope,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, IRespawnService respawnService, IClock clock,
            ICharacterListService characterList, ILevelRequirementService levelRequirementService,
            IDao<CompletedTimeSpaceDto, Guid> completedTimeSpaceDao, List<ScriptedInstanceDto> scriptedInstances,
            IRandomProvider random, ISkillPointService skillPointService)
        : ICharacterCreationService
    {
        private readonly ILogger<CharacterCreationService> logger = loggerFactory.CreateLogger<CharacterCreationService>();

        private static readonly Duration SlotWait = Duration.FromDays(7);

        private static readonly Duration MartialArtistWait = Duration.FromDays(30);

        private readonly WorldConfiguration _worldConfiguration = worldConfiguration.Value;

        // The creation screen offers two hairstyles and the first ten colours; every other one is bought with an item.
        private static bool IsOfferedHair(CharacterCreationRequest request) =>
            request.HairStyle <= HairStyleType.HairStyleB && request.HairColor <= HairColorType.PinkRed;

        private static List<TItem> ResolvePack<TItem>(
            Dictionary<string, Dictionary<StarterOrigin, List<TItem>>> packs,
            CharacterClassType @class,
            StarterOrigin origin,
            List<TItem> fallback)
        {
            return packs.TryGetValue(@class.ToString(), out var byOrigin)
                && byOrigin.TryGetValue(origin, out var list)
                ? list
                : fallback;
        }

        private static QuicklistEntryDto[] StarterQuicklist(long characterId) =>
        [
            new() { Id = Guid.NewGuid(), CharacterId = characterId, Slot = 1, Type = 0, IconType = 2, IconVNum = 0 },
            new() { Id = Guid.NewGuid(), CharacterId = characterId, Slot = 9, Type = 1, IconType = 3, IconVNum = 1 },
            new() { Id = Guid.NewGuid(), CharacterId = characterId, Slot = 0, Type = 1, IconType = 1, IconVNum = 1 },
            new() { Id = Guid.NewGuid(), CharacterId = characterId, Slot = 8, Type = 1, IconType = 1, IconVNum = 16 },
        ];

        private List<short> TimeSpacesBelow(byte level) => scriptedInstances
            .Where(s => s.Type == ScriptedInstanceType.TimeSpace && s.LevelMinimum < level)
            .Select(s => s.TimeSpaceId)
            .OfType<short>()
            .Distinct()
            .ToList();

        private async Task<bool> StoreAsync(CharacterDto character, InventoryService.Inventory inventory,
            List<IItemInstance> boundItems, List<short> skills,
            List<short> clearedTimeSpaces)
        {
            try
            {
                await using var transaction = daoTransactionScope.Begin();
                var stored = await characterDao.TryInsertOrUpdateAsync(character);
                if (stored == null)
                {
                    return false;
                }

                var characterId = stored.CharacterId;
                foreach (var item in inventory.Values)
                {
                    item.CharacterId = characterId;
                }

                foreach (var item in boundItems)
                {
                    item.BoundCharacterId = characterId;
                }

                var written = await characterSkillDao.TryInsertOrUpdateAsync(skills.Distinct().Select(skill =>
                        new CharacterSkillDto { CharacterId = characterId, SkillVNum = skill, Id = Guid.NewGuid(), IsStarterSkill = true }).ToArray())
                    && await quicklistEntryDao.TryInsertOrUpdateAsync(StarterQuicklist(characterId))
                    && await itemInstanceDao.TryInsertOrUpdateAsync(inventory.Values.Select(s => s.ItemInstance).ToArray())
                    && await inventoryItemInstanceDao.TryInsertOrUpdateAsync(inventory.Values.ToArray())
                    && await completedTimeSpaceDao.TryInsertOrUpdateAsync(clearedTimeSpaces.Select(id =>
                        new CompletedTimeSpaceDto { Id = Guid.NewGuid(), CharacterId = characterId, TimeSpaceId = id }).ToArray());
                if (!written)
                {
                    return false;
                }

                await transaction.CommitAsync();
                return true;
            }
            catch (DbException e)
            {
                logger.LogError(e, logLanguage[LogLanguageKey.CHARACTER_CREATION_NOT_COMMITTED], character.Name);
                return false;
            }
        }

        private async Task<bool> IsNameTakenAsync(string name)
        {
            var serverId = _worldConfiguration.ServerId;
            return await characterDao.FirstOrDefaultAsync(s =>
                (s.Name == name) && (s.State == CharacterState.Active) && (s.ServerId == serverId)) != null;
        }

        private async Task<Duration> WaitLeftAsync(Duration wait, Expression<Func<CharacterDto, bool>> isFreedCharacter)
        {
            var deletedAt = await characterDao.Where(isFreedCharacter)
                .Where(s => s.State == CharacterState.Inactive)
                .MaxAsync(s => s.DeletedAt);
            var left = deletedAt + wait - clock.GetCurrentInstant();
            return left > Duration.Zero ? left.Value : Duration.Zero;
        }

        public async Task CreateFromJobAsync(ClientSession clientSession, CharacterCreationRequest request)
        {
            if (!clientSession.IsOnCharacterScreen)
            {
                return;
            }

            if (request.Class == CharacterClassType.MartialArtist)
            {
                var accountId = clientSession.Account.AccountId;
                var serverId = _worldConfiguration.ServerId;
                var alreadyMartialArtist = await characterDao.FirstOrDefaultAsync(s =>
                    (s.AccountId == accountId) && (s.ServerId == serverId) &&
                    (s.Class == CharacterClassType.MartialArtist) && (s.State == CharacterState.Active));
                if (alreadyMartialArtist != null)
                {
                    await clientSession.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.YouCanOnlyHaveOneMartialArtist));
                    return;
                }

                var martialArtistWait = await WaitLeftAsync(MartialArtistWait, s =>
                    (s.AccountId == accountId) && (s.ServerId == serverId) && (s.Class == CharacterClassType.MartialArtist));
                if (martialArtistWait > Duration.Zero)
                {
                    await clientSession.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CreateMartialTimeRemaining, 4,
                        (int)Math.Ceiling(martialArtistWait.TotalDays)));
                    return;
                }

                if (!_worldConfiguration.AllClassAvailableOnCreate)
                {
                    var requiredLevel = levelRequirementService.MartialArtistAccountLevel;
                    var experiencedCharacter = await characterDao.FirstOrDefaultAsync(s =>
                        (s.Level >= requiredLevel) && (s.AccountId == accountId) && (s.ServerId == serverId) &&
                        (s.State == CharacterState.Active));
                    if (experiencedCharacter == null)
                    {
                        return;
                    }
                }
            }

            await CreateAsync(clientSession, request);
        }

        public async Task CreateAsync(ClientSession clientSession, CharacterCreationRequest packet)
        {
            if (!clientSession.IsOnCharacterScreen || !IsOfferedHair(packet))
            {
                return;
            }

            var accountId = clientSession.Account.AccountId;
            var slot = packet.Slot;
            var serverId = _worldConfiguration.ServerId;
            var characterName = packet.Name;
            if (await characterDao.FirstOrDefaultAsync(s =>
                (s.AccountId == accountId) && (s.Slot == slot) && (s.State == CharacterState.Active) && (s.ServerId == serverId)) != null)
            {
                return;
            }

            var slotWait = await WaitLeftAsync(SlotWait, s => (s.AccountId == accountId) && (s.Slot == slot) && (s.ServerId == serverId));
            if (slotWait > Duration.Zero)
            {
                await clientSession.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CharacterSlotLockedAfterDeletion, 4,
                    (int)Math.Ceiling(slotWait.TotalHours)));
                return;
            }

            if (characterName != null && NameRules.HasOnlyAllowedCharacters(characterName))
            {
                if (!await IsNameTakenAsync(characterName))
                {
                    var @class = packet.Class;
                    var level = levelRequirementService.GetCreationLevel(@class, _worldConfiguration.AllClassAvailableOnCreate);
                    var jobLevel = levelRequirementService.GetCreationJobLevel(@class, _worldConfiguration.AllClassAvailableOnCreate);
                    var story = _worldConfiguration.CreationStory(@class);
                    var start = story?.Place is { } place
                        ? (place.MapId, X: (short)random.Next(place.MinX, place.MaxX + 1),
                            Y: (short)random.Next(place.MinY, place.MaxY + 1))
                        : respawnService.GetDefaultLocation(RespawnType.DefaultAct1);
                    var chara = new CharacterDto
                    {
                        Class = @class,
                        Gender = packet.Gender,
                        HairColor = packet.HairColor,
                        HairStyle = packet.HairStyle,
                        // Loading brings these down to the maximum, which its skills and gear raise.
                        Hp = int.MaxValue,
                        Mp = int.MaxValue,
                        JobLevel = jobLevel,
                        Level = level,
                        MapId = start.MapId,
                        MapX = start.X,
                        MapY = start.Y,
                        MaxMateCount = 10,
                        MaxPartnerCount = MateSlotExtensions.BasePartnerSlots,
                        Reput = story?.Reputation ?? 0,
                        SpPoint = 10000,
                        MasterArenaResetAt = clock.GetCurrentInstant(),
                        SpPointsRefilledAt = clock.GetCurrentInstant(),
                        Act4ResetAt = clock.GetCurrentInstant(),
                        RankingMonthAt = clock.GetCurrentInstant(),
                        SpAdditionPoint = story?.AdditionalSpecialistPoints ?? 0,
                        WithheldSkillPoints = skillPointService.GetSkillPoints(@class, jobLevel)
                            - skillPointService.GetSkillPoints(@class, levelRequirementService.GetCreationJobLevel(@class, false)),
                        Name = characterName,
                        Slot = slot,
                        AccountId = accountId,
                        State = CharacterState.Active,
                        PetAutoRelive = true,
                        PartnerAutoRelive = true,
                        MouseAimLock = true,
                        QuickGetUp = @class == CharacterClassType.Adventurer,
                        Faction = @class == CharacterClassType.Adventurer ? FactionType.Neutral : FactionType.Angel,
                        ServerId = _worldConfiguration.ServerId
                    };
                    // Everything is built before anything is written, and written in one transaction:
                    // a creation that fails must not leave a character without its equipment and skills.
                    var origin = _worldConfiguration.CreationOrigin(@class);
                    var inventory = new InventoryService.Inventory();
                    var boundItems = new List<IItemInstance>();
                    try
                    {
                        foreach (var itemToAdd in ResolvePack(_worldConfiguration.BasicEquipments, @class, origin, new List<BasicEquipment>()))
                        {
                            var item = itemBuilderService.Create(itemToAdd.VNum, itemToAdd.Amount, itemToAdd.Rare, itemToAdd.Upgrade);
                            item.IsLimited = itemToAdd.IsLimited;
                            if (itemToAdd.IsBound)
                            {
                                boundItems.Add(item);
                            }

                            if (itemToAdd.SpLevel > 0 && item is SpecialistInstance card)
                            {
                                card.SpLevel = itemToAdd.SpLevel;
                            }

                            if (inventoryService.AddItemToPocket(new InventoryHolder(inventory, []), InventoryItemInstance.Create(item, 0), itemToAdd.NoscorePocketType) is not { Count: > 0 })
                            {
                                throw new InvalidOperationException($"Starter item {itemToAdd.VNum} does not fit in {itemToAdd.NoscorePocketType}.");
                            }
                        }
                    }
                    catch (InvalidOperationException e)
                    {
                        logger.LogError(e, logLanguage[LogLanguageKey.STARTER_ITEMS_FAILED], @class, characterName);
                        await clientSession.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CreationFailed));
                        return;
                    }

                    // The primary and secondary attack and the capture skill, which every character
                    // has whatever its class; BasicSkills adds what the class and origin bring.
                    var skillsToAdd = new List<short> { 200, 201, 209 };
                    skillsToAdd.AddRange(ResolvePack(_worldConfiguration.BasicSkills, @class, origin, new List<short>()));

                    if (!await StoreAsync(chara, inventory, boundItems, skillsToAdd,
                            story?.ClearsTimeSpacesBelowLevel == true ? TimeSpacesBelow(level) : []))
                    {
                        // Another channel may have taken the name between the check and the write.
                        if (await IsNameTakenAsync(characterName))
                        {
                            await clientSession.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CharacterNameAlreadyTaken));
                            return;
                        }

                        logger.LogError(logLanguage[LogLanguageKey.CHARACTER_NOT_STORED], characterName);
                        await clientSession.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CreationFailed));
                        return;
                    }

                    await clientSession.SendPacketAsync(new SuccessPacket());
                    await characterList.SendAsync(clientSession);
                }
                else
                {
                    await clientSession.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CharacterNameAlreadyTaken));
                }
            }
            else
            {
                await clientSession.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NameIsInvalid));
            }
        }
    }
}
