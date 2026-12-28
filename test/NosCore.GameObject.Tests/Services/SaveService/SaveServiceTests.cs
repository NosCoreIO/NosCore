//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Messaging;
using NosCore.Algorithm.LoyaltyService;
using NosCore.GameObject.Mapping;
using NosCore.Database.Mapping;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Interaction;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.Database;
using NosCore.Database.Entities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.CharacterService.Parts;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.SaveService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging.Abstractions;
using SpecLight;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Tests.Services.SaveService
{
    [TestClass]
    public class SaveServiceTests
    {
        private TestWorld World;
        private ClientSession Session;
        private ISaveService Service;
        private IItemGenerationService ItemProvider;
        private IDao<CharacterQuestObjectiveDto, Guid> CharacterQuestObjectiveDao;
        private IDao<CharacterQuestDto, Guid> CharacterQuestDao;
        private IDao<IItemInstanceDto?, Guid> ItemInstanceDao;
        private IDao<InventoryItemInstanceDto, Guid> InventoryItemInstanceDao;
        private IDao<StaticBuffDto, long> StaticBuffDao;
        private IDao<RespawnDto, long> RespawnDao;
        private IDao<StaticBonusDto, long> StaticBonusDao;
        private BuffService Buffs;
        private StaticBuffService StaticBuffs;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            ItemProvider = World.GenerateItemProvider();

            // Every DAO has to share one database: inside the transaction scope they all
            // write through the scope's context.
            var contextBuilder = World.DbContextBuilder;

            var itemInstanceDao = new Dao<ItemInstance, IItemInstanceDto?, Guid>(NullLogger<Dao<ItemInstance, IItemInstanceDto?, Guid>>.Instance, TestLocalizers.DaoLog, contextBuilder, EntityMapper.Instance);
            var inventoryItemInstanceDao = new Dao<Database.Entities.InventoryItemInstance, InventoryItemInstanceDto, Guid>(NullLogger<Dao<Database.Entities.InventoryItemInstance, InventoryItemInstanceDto, Guid>>.Instance, TestLocalizers.DaoLog, contextBuilder, EntityMapper.Instance);
            var staticBonusDao = new Dao<StaticBonus, StaticBonusDto, long>(NullLogger<Dao<StaticBonus, StaticBonusDto, long>>.Instance, TestLocalizers.DaoLog, contextBuilder, EntityMapper.Instance);
            StaticBonusDao = staticBonusDao;
            var quicklistEntriesDao = new Dao<QuicklistEntry, QuicklistEntryDto, Guid>(NullLogger<Dao<QuicklistEntry, QuicklistEntryDto, Guid>>.Instance, TestLocalizers.DaoLog, contextBuilder, EntityMapper.Instance);
            var titleDao = new Dao<Title, TitleDto, Guid>(NullLogger<Dao<Title, TitleDto, Guid>>.Instance, TestLocalizers.DaoLog, contextBuilder, EntityMapper.Instance);
            var characterQuestDao = new Dao<Database.Entities.CharacterQuest, CharacterQuestDto, Guid>(NullLogger<Dao<Database.Entities.CharacterQuest, CharacterQuestDto, Guid>>.Instance, TestLocalizers.DaoLog, contextBuilder, EntityMapper.Instance);
            var characterQuestObjectiveDao = new Dao<Database.Entities.CharacterQuestObjective, CharacterQuestObjectiveDto, Guid>(NullLogger<Dao<Database.Entities.CharacterQuestObjective, CharacterQuestObjectiveDto, Guid>>.Instance, TestLocalizers.DaoLog, contextBuilder, EntityMapper.Instance);
            CharacterQuestObjectiveDao = characterQuestObjectiveDao;
            CharacterQuestDao = characterQuestDao;
            ItemInstanceDao = itemInstanceDao;
            InventoryItemInstanceDao = inventoryItemInstanceDao;
            var respawnDao = new Dao<Database.Entities.Respawn, RespawnDto, long>(NullLogger<Dao<Database.Entities.Respawn, RespawnDto, long>>.Instance, TestLocalizers.DaoLog, contextBuilder, EntityMapper.Instance);
            RespawnDao = respawnDao;

            Buffs = World.Create<BuffService>();
            StaticBuffDao = new Dao<StaticBuff, StaticBuffDto, long>(NullLogger<Dao<StaticBuff, StaticBuffDto, long>>.Instance, TestLocalizers.DaoLog, contextBuilder, EntityMapper.Instance);
            StaticBuffs = new StaticBuffService(StaticBuffDao, Buffs, new Mock<ICardCatalog>().Object, World.Clock);

            var minilandService = new Mock<IMinilandService>();
            minilandService.Setup(s => s.SaveAsync(It.IsAny<long>())).Returns(Task.CompletedTask);

            var mates = new NosCore.GameObject.Services.MateService.MateService(World.MateDao,
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto>()),
                new NosCore.Core.Services.IdService.IdService<NosCore.GameObject.Services.MateService.Mate>(2000000),
                World.Create<NosCore.GameObject.Services.MateService.MateStatsService>(),
                NullLogger<NosCore.GameObject.Services.MateService.MateService>.Instance, TestLocalizers.Log, new NosCore.GameObject.Services.MateService.PartnerSkillCatalog(new()), new LoyaltyService(), World.Create<IGameEventDispatcher>(), World.Create<NosCore.GameObject.Services.MateService.TeamPresenceService>(), World.Create<ICardCatalog>());
            Build = titles => new GameObject.Services.SaveService.SaveService(
                World.CharacterDao,
                World.AccountDao,
                [
                    new InventoryPart(itemInstanceDao, inventoryItemInstanceDao, ItemProvider, World.Create<NosCore.GameObject.Services.ShellOptionService.ShellOptionService>(),
                        NullLogger<InventoryPart>.Instance, World.LogLanguageLocalizer),
                    new QuestPart(characterQuestDao, characterQuestObjectiveDao, World.Create<IQuestCatalog>(), [], World.LogLanguageLocalizer),
                    new QuicklistPart(quicklistEntriesDao),
                    new StaticBonusPart(staticBonusDao),
                    new TitlePart(titles),
                    new RespawnPart(respawnDao),
                    new StaticBuffPart(StaticBuffs),
                    new MatePart(mates),
                    new MinilandPart(minilandService.Object),
                ],
                new DaoTransactionScope(contextBuilder),
                NullLogger<NosCore.GameObject.Services.SaveService.SaveService>.Instance,
                World.LogLanguageLocalizer,
                World.Clock);
            Service = Build(titleDao);
        }

        private Func<IDao<TitleDto, Guid>, ISaveService>? Build;

        [TestMethod]
        public async Task AStoredSaveReportsSuccess()
        {
            Assert.IsTrue(await Service.SaveAsync(Session));
        }

        [TestMethod]
        public async Task APartnersSaveCannotOverwriteTheHandedOverFighter()
        {
            var partner = await World.CreateSessionAsync();
            var id = Session.Character.CharacterId;
            Assert.IsTrue(await Service.SaveWithSurrenderAsync(Session, CharacterMapping.Save(Session.Character)));
            await Session.HandOverAsync();
            Assert.IsTrue(Session.IsHandedOver);

            var saved = await Service.SaveTogetherAsync(partner.Character, Session.Character);

            Assert.AreEqual(1, (await World.CharacterDao.FirstOrDefaultAsync(c => c.CharacterId == id))?.TalentSurrender);
            Assert.IsFalse(saved);
        }

        [TestMethod]
        public async Task OnlyTheDepartingRowIncludesTheSurrender()
        {
            Session.Character.TalentSurrender = 2;
            var id = Session.Character.CharacterId;

            var snapshot = CharacterMapping.Save(Session.Character);
            var departingHp = snapshot.Hp;
            Session.Character.Hp = 0;

            Assert.IsTrue(await Service.SaveWithSurrenderAsync(Session, snapshot));

            var stored = await World.CharacterDao.FirstOrDefaultAsync(c => c.CharacterId == id);
            Assert.AreEqual(departingHp, stored?.Hp);
            Assert.AreEqual(3, stored?.TalentSurrender);
            Assert.AreEqual(2, Session.Character.TalentSurrender);
        }

        [TestMethod]
        public async Task ASaveRemembersWhenTheCharacterWasLastOnline()
        {
            var characterId = Session.Character.CharacterId;

            await Service.SaveAsync(Session);

            var stored = await World.CharacterDao.FirstOrDefaultAsync(c => c.CharacterId == characterId);
            Assert.AreEqual(World.Clock.GetCurrentInstant(), stored?.LastOnlineAt);
        }

        [TestMethod]
        public async Task ARolledBackSaveReportsFailure()
        {
            var titles = DaoMock.Create<TitleDto, Guid>();
            titles.Setup(d => d.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<TitleDto>>())).ReturnsAsync(false);

            Assert.IsFalse(await Build.NotNull()(titles.Object).SaveAsync(Session));
        }

        [TestMethod]
        public async Task ADatabaseFailureReportsFailure()
        {
            var titles = DaoMock.Create<TitleDto, Guid>();
            titles.Setup(d => d.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<TitleDto>>())).ThrowsAsync(new LostConnection());

            Assert.IsFalse(await Build.NotNull()(titles.Object).SaveAsync(Session));
        }

        [TestMethod]
        public async Task AnyOtherFailureReachesTheCaller()
        {
            var titles = DaoMock.Create<TitleDto, Guid>();
            titles.Setup(d => d.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<TitleDto>>())).ThrowsAsync(new InvalidOperationException());

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Build.NotNull()(titles.Object).SaveAsync(Session));
        }

        private sealed class LostConnection : DbException;

        [TestMethod]
        public async Task SavingWritesThePetsCurrentState()
        {
            var pet = await OwnedPetAsync();
            pet.Loyalty = 2500;
            pet.Experience = 9;

            await Service.SaveAsync(Session);

            var row = (await World.MateDao.FirstOrDefaultAsync(s => s.MateId == pet.MateId)).NotNull();
            Assert.AreEqual(2500, row.Loyalty);
            Assert.AreEqual(9, row.Experience);
        }

        [TestMethod]
        public async Task SavingTwiceKeepsOneRow()
        {
            await OwnedPetAsync();

            await Service.SaveAsync(Session);
            await Service.SaveAsync(Session);

            var characterId = Session.Character.CharacterId;
            Assert.AreEqual(1, (await World.MateDao.Where(s => s.CharacterId == characterId).ToListAsync()).NotNull().Count());
        }

        [TestMethod]
        public async Task ANewPlaceOfRevivalLeavesAnotherCharactersRowAlone()
        {
            var other = await RespawnDao.TryInsertOrUpdateAsync(new RespawnDto
            {
                CharacterId = Session.Character.CharacterId + 1, MapId = 1, X = 80, Y = 116, RespawnMapTypeId = RespawnType.DefaultAct1,
            }).OrThrowAsync();
            var respawn = new RespawnDto
            {
                CharacterId = Session.Character.CharacterId, MapId = 2550, X = 23, Y = 34, RespawnMapTypeId = RespawnType.DefaultAct1,
            };
            Session.Character.Respawns.Add(respawn);

            await Service.SaveAsync(Session);
            await Service.SaveAsync(Session);

            var otherRow = (await RespawnDao.FirstOrDefaultAsync(r => r.RespawnId == other.RespawnId)).NotNull();
            Assert.AreEqual(Session.Character.CharacterId + 1, otherRow.CharacterId);
            Assert.AreEqual((short)1, otherRow.MapId);
            Assert.AreNotEqual(other.RespawnId, respawn.RespawnId);
            var characterId = Session.Character.CharacterId;
            var own = (await RespawnDao.Where(r => r.CharacterId == characterId).ToListAsync()).NotNull().Single();
            Assert.AreEqual((short)2550, own.MapId);
        }

        [TestMethod]
        public async Task ANewStaticBonusKeepsItsRowAcrossSaves()
        {
            var bonus = new StaticBonusDto
            {
                CharacterId = Session.Character.CharacterId,
                DateEnd = World.Clock.GetCurrentInstant().Plus(NodaTime.Duration.FromDays(30)),
                StaticBonusType = StaticBonusType.MedalOfErenia,
            };
            Session.Character.StaticBonusList.Add(bonus);
            var characterId = Session.Character.CharacterId;

            Assert.IsTrue(await Service.SaveAsync(Session));
            var first = (await StaticBonusDao.Where(s => s.CharacterId == characterId).ToListAsync()).NotNull().Single();
            Assert.IsTrue(await Service.SaveAsync(Session));
            var second = (await StaticBonusDao.Where(s => s.CharacterId == characterId).ToListAsync()).NotNull().Single();

            Assert.AreEqual(first.StaticBonusId, bonus.StaticBonusId);
            Assert.AreEqual(first.StaticBonusId, second.StaticBonusId);
        }

        [TestMethod]
        public async Task ACharacterSavedWhileSealedIsStoredDead()
        {
            Session.Character.Hp = 50;
            Session.Character.IsAlive = false;
            Session.Character.DownState = LifeState.Sealed;
            var characterId = Session.Character.CharacterId;

            Assert.IsTrue(await Service.SaveAsync(Session));

            var stored = await World.CharacterDao.FirstOrDefaultAsync(s => s.CharacterId == characterId);
            Assert.AreEqual(0, stored?.Hp);
            Assert.AreEqual(50, Session.Character.Hp);
        }

        private async Task<NosCore.GameObject.Services.MateService.Mate> OwnedPetAsync()
        {
            var pet = TestMates.Pet(Session.Character.CharacterId);
            var row = await World.MateDao.TryInsertOrUpdateAsync(GameObjectMapper.ToMateDto(pet)).OrThrowAsync();
            pet.MateId = row.MateId;
            Session.Character.Mates[pet.MateTransportId] = pet;
            return pet;
        }

        [TestMethod]
        public async Task SavingCharacterShouldPersistData()
        {
            await new Spec("Saving character should persist data")
                .GivenAsync(CharacterHasModifiedGold)
                .WhenAsync(SavingCharacter)
                .ThenAsync(GoldShouldBePersisted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SavingStoresTheTimeLeftOnAStaticBuff()
        {
            await Buffs.ApplyStaticAsync(Session.Character, new CardDto { CardId = 121 }, [], NodaTime.Duration.FromMinutes(30));

            await Service.SaveAsync(Session);

            var characterId = Session.Character.CharacterId;
            var row = (await StaticBuffDao.Where(s => s.CharacterId == characterId).ToListAsync()).NotNull().Single();
            Assert.AreEqual(121, row.CardId);
            Assert.AreEqual(1800, row.RemainingTime);
        }

        [TestMethod]
        public async Task SavingCharacterShouldPersistOptions()
        {
            await new Spec("Saving character should persist the options window choices")
                .Given(CharacterHasChangedOptions)
                .WhenAsync(SavingCharacter)
                .ThenAsync(OptionsShouldBePersisted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SavingCharacterShouldPersistInventory()
        {
            await new Spec("Saving character should persist inventory")
                .GivenAsync(CharacterHasItemsInInventory)
                .WhenAsync(SavingCharacter)
                .ThenAsync(InventoryShouldBePersisted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SavingQuestObjectiveProgressShouldRoundTrip()
        {
            await new Spec("Quest objective progress should persist across reloads")
                .GivenAsync(CharacterHasQuestWithProgress)
                .WhenAsync(SavingCharacter)
                .ThenAsync(ObjectiveProgressShouldBePersisted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UpdatingObjectiveProgressShouldOverwrite()
        {
            await new Spec("Updating quest objective should overwrite the earlier count")
                .GivenAsync(CharacterHasQuestWithProgress)
                .WhenAsync(SavingCharacter)
                .GivenAsync(ProgressAdvances)
                .WhenAsync(SavingCharacter)
                .ThenAsync(ObjectiveProgressShouldReflectLatestCount)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGivenUpRepeatQuestIsNotSavedBesideItsDoneCopy()
        {
            await new Spec("A repeat of a done quest, once given up, is gone after the next save")
                .Given(CharacterDidAQuestAndTookItAgain)
                .WhenAsync(SavingCharacter)
                .Given(CharacterGivesUpTheRepeat)
                .WhenAsync(SavingCharacter)
                .ThenAsync(OnlyTheDoneCopyIsStored)
                .ExecuteAsync();
        }

        private readonly Guid _doneCopy = Guid.NewGuid();
        private readonly Guid _repeat = Guid.NewGuid();

        private void CharacterDidAQuestAndTookItAgain()
        {
            GameObject.Services.QuestService.CharacterQuest Copy(Guid id, NodaTime.Instant? completedOn) => new()
            {
                Id = id,
                CharacterId = Session.Character.VisualId,
                QuestId = 1500,
                CompletedOn = completedOn,
                Quest = new GameObject.Services.QuestService.Quest { QuestId = 1500, IsDaily = true, QuestObjectives = new List<QuestObjectiveDto>() }
            };
            Session.Character.Quests = new ConcurrentDictionary<Guid, GameObject.Services.QuestService.CharacterQuest>
            {
                [_doneCopy] = Copy(_doneCopy, World.Clock.GetCurrentInstant()),
                [_repeat] = Copy(_repeat, null),
            };
        }

        private void CharacterGivesUpTheRepeat() => Session.Character.Quests.TryRemove(_repeat, out _);

        private async Task OnlyTheDoneCopyIsStored()
        {
            var characterId = Session.Character.CharacterId;
            var stored = (await CharacterQuestDao.Where(q => q.CharacterId == characterId).ToListAsync()).Select(q => q.Id).ToList();
            CollectionAssert.AreEquivalent(new[] { _doneCopy }, stored);
        }

        private Guid _trackedCharacterQuestId;
        private Guid _trackedObjectiveId;

        private async Task CharacterHasQuestWithProgress()
        {
            _trackedCharacterQuestId = Guid.NewGuid();
            _trackedObjectiveId = Guid.NewGuid();
            var cq = new GameObject.Services.QuestService.CharacterQuest
            {
                Id = _trackedCharacterQuestId,
                CharacterId = Session.Character.VisualId,
                QuestId = 1500,
                Quest = new GameObject.Services.QuestService.Quest { QuestId = 1500, QuestObjectives = new List<QuestObjectiveDto>() }
            };
            cq.ObjectiveProgress[_trackedObjectiveId] = 2;
            Session.Character.Quests = new ConcurrentDictionary<Guid, GameObject.Services.QuestService.CharacterQuest>(
                new[] { new KeyValuePair<Guid, GameObject.Services.QuestService.CharacterQuest>(_trackedCharacterQuestId, cq) });
        }

        private async Task ProgressAdvances()
        {
            Session.Character.Quests[_trackedCharacterQuestId].ObjectiveProgress[_trackedObjectiveId] = 5;
        }

        private async Task ObjectiveProgressShouldBePersisted()
        {
            var rows = (await CharacterQuestObjectiveDao.Where(o => o.CharacterQuestId == _trackedCharacterQuestId).ToListAsync()).NotNull()
                .ToList();
            Assert.AreEqual(1, rows.Count);
            Assert.AreEqual(2, rows[0].Count);
        }

        private async Task ObjectiveProgressShouldReflectLatestCount()
        {
            var rows = (await CharacterQuestObjectiveDao.Where(o => o.CharacterQuestId == _trackedCharacterQuestId).ToListAsync()).NotNull()
                .ToList();
            Assert.AreEqual(1, rows.Count);
            Assert.AreEqual(5, rows[0].Count);
        }

        [TestMethod]
        public async Task SavingKeepsAnItemInstanceAnotherInventoryStillHolds()
        {
            await new Spec("Saving keeps an item instance another inventory still holds")
                .GivenAsync(CharacterHasItemsInInventory)
                .AndAsync(SavingCharacter)
                .AndAsync(AnotherCharactersInventoryHoldsTheSameInstance)
                .And(TheCharacterNoLongerHoldsTheItem)
                .WhenAsync(SavingCharacter)
                .ThenAsync(TheSharedInstanceShouldStillExist)
                .ExecuteAsync();
        }

        private Guid _sharedInstanceId;

        private async Task AnotherCharactersInventoryHoldsTheSameInstance()
        {
            var held = Session.Character.Inventory.Values.Single();
            _sharedInstanceId = held.ItemInstanceId;
            var other = await World.CreateSessionAsync();
            await InventoryItemInstanceDao.TryInsertOrUpdateAsync(new InventoryItemInstanceDto
            {
                Id = Guid.NewGuid(),
                CharacterId = other.Character.CharacterId,
                ItemInstanceId = _sharedInstanceId,
                Slot = 0,
                Type = held.Type
            }).OrThrowAsync();
        }

        private void TheCharacterNoLongerHoldsTheItem()
        {
            Session.Character.Inventory.Remove(_sharedInstanceId);
        }

        private async Task TheSharedInstanceShouldStillExist()
        {
            var id = _sharedInstanceId;
            Assert.IsNotNull(await ItemInstanceDao.FirstOrDefaultAsync(s => s.Id == id));
        }

        [TestMethod]
        public async Task SavingNonCharacterEntityShouldNotThrow()
        {
            await new Spec("Saving non-character entity should not throw")
                .WhenAsync(SavingNonCharacterEntity)
                .Then(NoExceptionShouldBeThrown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SavingCharacterPersistsTheAccountsBankGold()
        {
            await new Spec("Saving the character writes its bank gold to the account")
                .Given(CharacterHasBankGold_, 123_456L)
                .WhenAsync(SavingCharacter)
                .ThenAsync(PersistedBankGoldShouldBe_, 123_456L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SavingCharacterPersistsItsFaction()
        {
            await new Spec("Saving the character writes its faction")
                .Given(CharacterJoins_, FactionType.Demon)
                .WhenAsync(SavingCharacter)
                .ThenAsync(PersistedFactionShouldBe_, FactionType.Demon)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SavingCharacterPersistsItsClassGenderAndHair()
        {
            await new Spec("Saving the character writes its class, gender and hair")
                .Given(CharacterChangesClass_GenderAndHair_, CharacterClassType.Swordsman, GenderType.Female)
                .WhenAsync(SavingCharacter)
                .ThenAsync(PersistedAppearanceShouldBe_, CharacterClassType.Swordsman, GenderType.Female)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SavingCharacterPersistsItsProgress()
        {
            await new Spec("Saving the character writes its levels, experience, reputation and points")
                .Given(CharacterHasProgressed)
                .WhenAsync(SavingCharacter)
                .ThenAsync(PersistedProgressShouldMatch)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SavingCharacterWritesItsIdentity()
        {
            await new Spec("Saving the character writes its name, slot and prefix")
                .Given(TheCharacterHasAPrefix)
                .WhenAsync(SavingCharacter)
                .ThenAsync(PersistedIdentityShouldBeUnchanged)
                .ExecuteAsync();
        }

        private void CharacterHasProgressed()
        {
            var character = Session.Character;
            character.Level = 72;
            character.LevelXp = 1_234_567;
            character.JobLevel = 55;
            character.JobLevelXp = 89_000;
            character.HeroLevel = 12;
            character.HeroLevelXp = 456_789;
            character.Reputation = 250_000;
            character.Dignity = -150;
            character.Compliment = 33;
            character.SpPoint = 7_000;
            character.SpAdditionPoint = 420_000;
            character.Biography = "Saved by the save service";
        }

        private async Task PersistedProgressShouldMatch()
        {
            var characterId = Session.Character.CharacterId;
            var persisted = (await World.CharacterDao.FirstOrDefaultAsync(c => c.CharacterId == characterId)).NotNull();
            Assert.AreEqual((byte)72, persisted.Level);
            Assert.AreEqual(1_234_567, persisted.LevelXp);
            Assert.AreEqual((byte)55, persisted.JobLevel);
            Assert.AreEqual(89_000, persisted.JobLevelXp);
            Assert.AreEqual((byte)12, persisted.HeroLevel);
            Assert.AreEqual(456_789, persisted.HeroXp);
            Assert.AreEqual(250_000, persisted.Reput);
            Assert.AreEqual((short)-150, persisted.Dignity);
            Assert.AreEqual((short)33, persisted.Compliment);
            Assert.AreEqual(7_000, persisted.SpPoint);
            Assert.AreEqual(420_000, persisted.SpAdditionPoint);
            Assert.AreEqual("Saved by the save service", persisted.Biography);
        }

        private string _storedName = string.Empty;
        private byte _storedSlot;

        private void TheCharacterHasAPrefix()
        {
            var character = Session.Character;
            character.Prefix = "Hero";
            _storedName = character.Name;
            _storedSlot = character.Slot;
        }

        private async Task PersistedIdentityShouldBeUnchanged()
        {
            var characterId = Session.Character.CharacterId;
            var persisted = (await World.CharacterDao.FirstOrDefaultAsync(c => c.CharacterId == characterId)).NotNull();
            Assert.AreEqual("Hero", persisted.Prefix);
            Assert.AreEqual(_storedName, persisted.Name);
            Assert.AreEqual(_storedSlot, persisted.Slot);
        }

        private void CharacterChangesClass_GenderAndHair_(CharacterClassType characterClass, GenderType gender)
        {
            Session.Character.Class = characterClass;
            Session.Character.Gender = gender;
            Session.Character.HairStyle = HairStyleType.HairStyleB;
            Session.Character.HairColor = HairColorType.DarkPurple;
        }

        private async Task PersistedAppearanceShouldBe_(CharacterClassType characterClass, GenderType gender)
        {
            var characterId = Session.Character.CharacterId;
            var persisted = (await World.CharacterDao.FirstOrDefaultAsync(c => c.CharacterId == characterId)).NotNull();
            Assert.AreEqual(characterClass, persisted.Class);
            Assert.AreEqual(gender, persisted.Gender);
            Assert.AreEqual(HairStyleType.HairStyleB, persisted.HairStyle);
            Assert.AreEqual(HairColorType.DarkPurple, persisted.HairColor);
        }

        private void CharacterJoins_(FactionType faction)
        {
            Session.Character.Faction = faction;
        }

        private async Task PersistedFactionShouldBe_(FactionType expected)
        {
            var characterId = Session.Character.CharacterId;
            var persisted = (await World.CharacterDao.FirstOrDefaultAsync(c => c.CharacterId == characterId)).NotNull();
            Assert.AreEqual(expected, persisted.Faction);
        }

        private void CharacterHasBankGold_(long bankGold)
        {
            Session.Character.BankGold = bankGold;
        }

        private async Task PersistedBankGoldShouldBe_(long expected)
        {
            var accountId = Session.Character.Account.AccountId;
            var persisted = (await World.AccountDao.FirstOrDefaultAsync(a => a.AccountId == accountId)).NotNull();
            Assert.AreEqual(expected, persisted.BankMoney);
        }

        [TestMethod]
        public async Task SavingOnBaseMapPersistsPositionAsMapXY()
        {
            await new Spec("Saving while on a BaseMap writes PositionX/Y to MapX/Y")
                .GivenAsync(CharacterIsOnBaseMap)
                .And(CharacterPositionIs_, (short)50, (short)60)
                .WhenAsync(SavingCharacter)
                .ThenAsync(PersistedMapXYShouldBe_, (short)50, (short)60)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SavingOnTheWayToAnotherChannelKeepsTheDestination()
        {
            await new Spec("Saving on the way to another channel keeps the destination map and spot")
                .GivenAsync(CharacterIsOnBaseMapAtPosition_, (short)50, (short)60)
                .And(CharacterIsHeadingTo_, (short)130, (short)12, (short)38)
                .WhenAsync(SavingCharacter)
                .ThenAsync(PersistedMapXYShouldBe_, (short)12, (short)38)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SavingInsideMinilandKeepsPreviousMapXYValue()
        {
            await new Spec("Saving while on a non-base instance preserves the previously persisted MapX/Y")
                .GivenAsync(CharacterIsOnBaseMapAtPosition_, (short)48, (short)132)
                .WhenAsync(SavingCharacter)
                .Given(CharacterIsNowInsideAMinilandAtPosition_, (short)5, (short)8)
                .WhenAsync(SavingCharacter)
                .ThenAsync(PersistedMapXYShouldBe_, (short)48, (short)132)
                .ExecuteAsync();
        }

        private async Task CharacterIsOnBaseMap()
        {
            Session.Character.MapInstance.MapInstanceType = MapInstanceType.BaseMapInstance;
        }

        private async Task CharacterIsOnBaseMapAtPosition_(short x, short y)
        {
            Session.Character.MapInstance.MapInstanceType = MapInstanceType.BaseMapInstance;
            Session.Character.PositionX = x;
            Session.Character.PositionY = y;
        }

        private void CharacterIsHeadingTo_(short mapId, short x, short y)
        {
            Session.Character.HeadedTo = new HomeCell(mapId, x, y);
        }

        private void CharacterPositionIs_(short x, short y)
        {
            Session.Character.PositionX = x;
            Session.Character.PositionY = y;
        }

        private void CharacterIsNowInsideAMinilandAtPosition_(short x, short y)
        {
            var miniland = World.GetMap(World.MinilandId);
            miniland.MapInstanceType = MapInstanceType.NormalInstance;
            Assert.IsTrue(GameObject.Services.MapChangeService.MapChangeService.MovePlayer(Session, Session.Character.MapInstance, miniland, x, y));
        }

        private async Task PersistedMapXYShouldBe_(short expectedX, short expectedY)
        {
            var characterId = Session.Character.CharacterId;
            var persisted = await World.CharacterDao.FirstOrDefaultAsync(c =>
                c.CharacterId == characterId);
            Assert.IsNotNull(persisted);
            Assert.AreEqual(expectedX, persisted.MapX);
            Assert.AreEqual(expectedY, persisted.MapY);
        }

        private bool SaveCompleted;

        private async Task CharacterHasModifiedGold()
        {
            Session.Character.Gold = 999999;
        }

        private async Task CharacterHasItemsInInventory()
        {
            var item = ItemProvider.Create(1012, 50);
            World.InventoryService.AddItemToPocket(Session.Character,
                GameObject.Services.InventoryService.InventoryItemInstance.Create(item, Session.Character.CharacterId));
        }

        private async Task SavingCharacter()
        {
            await Service.SaveAsync(Session);
            SaveCompleted = true;
        }

        private async Task SavingNonCharacterEntity()
        {
            await Service.SaveAsync(Session);
            SaveCompleted = true;
        }

        private async Task GoldShouldBePersisted()
        {
            var characterId = Session.Character.CharacterId;
            var character = await World.CharacterDao.FirstOrDefaultAsync(c =>
                c.CharacterId == characterId);
            Assert.IsNotNull(character);
            Assert.AreEqual(999999, character.Gold);
        }

        private async Task InventoryShouldBePersisted()
        {
            var characterId = Session.Character.CharacterId;
            var character = await World.CharacterDao.FirstOrDefaultAsync(c =>
                c.CharacterId == characterId);
            Assert.IsNotNull(character);
        }

        private void NoExceptionShouldBeThrown()
        {
            Assert.IsTrue(SaveCompleted);
        }

        private void CharacterHasChangedOptions()
        {
            foreach (var option in Enum.GetValues<GopPacketType>())
            {
                Session.Character.SetOption(option, true);
            }
        }

        private async Task OptionsShouldBePersisted()
        {
            var characterId = Session.Character.CharacterId;
            var row = (await World.CharacterDao.FirstOrDefaultAsync(s => s.CharacterId == characterId)).NotNull();
            Assert.IsTrue(row.ExchangeBlocked);
            Assert.IsTrue(row.FriendRequestBlocked);
            Assert.IsTrue(row.FamilyRequestBlocked);
            Assert.IsTrue(row.WhisperBlocked);
            Assert.IsTrue(row.GroupRequestBlocked);
            Assert.IsTrue(row.PetAutoRelive);
            Assert.IsTrue(row.PartnerAutoRelive);
            Assert.IsTrue(row.GroupSharing);
            Assert.IsTrue(row.MouseAimLock);
            Assert.IsTrue(row.HeroChatBlocked);
            Assert.IsTrue(row.QuickGetUp);
            Assert.IsTrue(row.EmoticonsBlocked);
            Assert.IsTrue(row.HpBlocked);
            Assert.IsTrue(row.BuffBlocked);
            Assert.IsTrue(row.MinilandInviteBlocked);
            Assert.IsTrue(row.HatInvisible);
            Assert.IsTrue(row.LockInterface);
            Assert.IsTrue(row.ToggleCooldown);
            Assert.IsTrue(row.ToggleHp);
        }
    }
}
