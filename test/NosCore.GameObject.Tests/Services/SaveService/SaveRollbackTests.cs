//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.CharacterService.Parts;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.SkillService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.SaveService
{
    [TestClass]
    public class SaveRollbackTests
    {
        private TestWorld World;
        private ClientSession _session;
        private Mock<IDaoTransaction> _transaction;
        private Mock<IDao<AccountDto, long>> _accounts;
        private Mock<IDao<CharacterDto, long>> _characters;
        private Mock<IDao<QuicklistEntryDto, Guid>> _quicklist;
        private Mock<IDao<IItemInstanceDto?, Guid>> _itemInstances;
        private Mock<IDao<InventoryItemInstanceDto, Guid>> _inventory;
        private Mock<IDao<StaticBonusDto, long>> _staticBonuses;
        private Mock<IStaticBuffService> _staticBuffs;
        private Mock<IDao<TitleDto, Guid>> _titles;
        private Mock<IMinilandService> _minilands;
        private Mock<IDao<CharacterQuestDto, Guid>> _quests;
        private Mock<IDao<CharacterQuestObjectiveDto, Guid>> _objectives;
        private Mock<IDao<RespawnDto, long>> _respawns;
        private Mock<IMateService> _mates;
        private Mock<ISkillService> _skills;
        private Mock<IDao<CompletedTimeSpaceDto, Guid>> _completedTimeSpaces;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _accounts = Succeeding<AccountDto, long>();
            _characters = Succeeding<CharacterDto, long>();
            _quicklist = Succeeding<QuicklistEntryDto, Guid>();
            _itemInstances = Succeeding<IItemInstanceDto?, Guid>();
            _inventory = Succeeding<InventoryItemInstanceDto, Guid>();
            _staticBonuses = Succeeding<StaticBonusDto, long>();
            _titles = Succeeding<TitleDto, Guid>();
            _quests = Succeeding<CharacterQuestDto, Guid>();
            _objectives = Succeeding<CharacterQuestObjectiveDto, Guid>();
            _respawns = Succeeding<RespawnDto, long>();

            _staticBuffs = World.Freeze<Mock<IStaticBuffService>>();
            _staticBuffs.Setup(s => s.SaveAsync(It.IsAny<PlayerComponentBundle>())).ReturnsAsync(true);
            _mates = World.Freeze<Mock<IMateService>>();
            _mates.Setup(s => s.SaveAsync(It.IsAny<long>(), It.IsAny<IEnumerable<Mate>>())).ReturnsAsync(true);
            _skills = World.Freeze<Mock<ISkillService>>();
            _skills.Setup(s => s.SaveAsync(It.IsAny<PlayerComponentBundle>())).ReturnsAsync(true);
            _completedTimeSpaces = Succeeding<CompletedTimeSpaceDto, Guid>();
            _session.Character.CompletedTimeSpaces = [6];
            _minilands = World.Freeze<Mock<IMinilandService>>();
            _minilands.Setup(s => s.SaveAsync(It.IsAny<long>())).Returns(Task.CompletedTask);
            _transaction = new Mock<IDaoTransaction>();
            World.Freeze<Mock<IDaoTransactionScope>>().Setup(s => s.Begin()).Returns(_transaction.Object);
        }

        private Mock<IDao<TDto, TPk>> Succeeding<TDto, TPk>()
        {
            var dao = World.Freeze<Mock<IDao<TDto, TPk>>>();
            dao.Setup(d => d.TryInsertOrUpdateAsync(It.IsAny<TDto>())).ReturnsAsync((TDto dto) => dto);
            dao.Setup(d => d.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<TDto>>())).ReturnsAsync(true);
            dao.Setup(d => d.TryDeleteAsync(It.IsAny<IEnumerable<TPk>>())).ReturnsAsync((IEnumerable<TDto>?)Array.Empty<TDto>());
            return dao;
        }

        private static void FailsToWrite<TDto, TPk>(Mock<IDao<TDto, TPk>> dao) =>
            dao.Setup(d => d.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<TDto>>())).ReturnsAsync(false);

        private static void FailsToDelete<TDto, TPk>(Mock<IDao<TDto, TPk>> dao) =>
            dao.Setup(d => d.TryDeleteAsync(It.IsAny<IEnumerable<TPk>>())).ReturnsAsync((IEnumerable<TDto>?)null);

        private static void FailsToWriteOne<TDto, TPk>(Mock<IDao<TDto, TPk>> dao) =>
#nullable disable
            dao.Setup(d => d.TryInsertOrUpdateAsync(It.IsAny<TDto>())).Returns(Task.FromResult<TDto>(default));
#nullable restore

        private Task<bool> SavingAsync() => World.Create<GameObject.Services.SaveService.SaveService>().SaveAsync(_session);

        [TestMethod]
        public async Task ASaveWhereEveryWriteWorksIsCommitted()
        {
            Assert.IsTrue(await SavingAsync());

            _transaction.Verify(t => t.CommitAsync(), Times.Once);
        }

        [TestMethod]
        [DataRow("account")]
        [DataRow("skill")]
        [DataRow("completed time-space")]
        [DataRow("character")]
        [DataRow("quicklist delete")]
        [DataRow("quicklist")]
        [DataRow("inventory delete")]
        [DataRow("item delete")]
        [DataRow("item")]
        [DataRow("inventory")]
        [DataRow("static bonus delete")]
        [DataRow("static bonus")]
        [DataRow("static buff")]
        [DataRow("title")]
        [DataRow("miniland")]
        [DataRow("quest delete")]
        [DataRow("quest")]
        [DataRow("objective delete")]
        [DataRow("objective")]
        [DataRow("respawn")]
        [DataRow("mate")]
        public async Task AnyFailedWriteRollsTheWholeSaveBack(string failing)
        {
            switch (failing)
            {
                case "account": FailsToWriteOne(_accounts); break;
                case "character": FailsToWriteOne(_characters); break;
                case "quicklist delete": FailsToDelete(_quicklist); break;
                case "quicklist": FailsToWrite(_quicklist); break;
                case "inventory delete": FailsToDelete(_inventory); break;
                case "item delete": FailsToDelete(_itemInstances); break;
                case "item": FailsToWrite(_itemInstances); break;
                case "inventory": FailsToWrite(_inventory); break;
                case "static bonus delete": FailsToDelete(_staticBonuses); break;
                case "static bonus": FailsToWrite(_staticBonuses); break;
                case "static buff": _staticBuffs.Setup(s => s.SaveAsync(It.IsAny<PlayerComponentBundle>())).ReturnsAsync(false); break;
                case "title": FailsToWrite(_titles); break;
                case "miniland": _minilands.Setup(s => s.SaveAsync(It.IsAny<long>())).ThrowsAsync(new CharacterSaveException("Miniland upsert")); break;
                case "quest delete": FailsToDelete(_quests); break;
                case "quest": FailsToWrite(_quests); break;
                case "objective delete": FailsToDelete(_objectives); break;
                case "objective": FailsToWrite(_objectives); break;
                case "respawn": FailsToWrite(_respawns); break;
                case "skill": _skills.Setup(s => s.SaveAsync(It.IsAny<PlayerComponentBundle>())).ReturnsAsync(false); break;
                case "completed time-space": FailsToWrite(_completedTimeSpaces); break;
                case "mate": _mates.Setup(s => s.SaveAsync(It.IsAny<long>(), It.IsAny<IEnumerable<Mate>>())).ReturnsAsync(false); break;
            }

            Assert.IsFalse(await SavingAsync());

            _transaction.Verify(t => t.CommitAsync(), Times.Never);
        }

        [TestMethod]
        public async Task AFailedWriteStopsTheWritesAfterIt()
        {
            FailsToWriteOne(_characters);

            await SavingAsync();

            _quicklist.Verify(d => d.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<QuicklistEntryDto>>()), Times.Never);
            _mates.Verify(s => s.SaveAsync(It.IsAny<long>(), It.IsAny<IEnumerable<Mate>>()), Times.Never);
        }
    }
}
