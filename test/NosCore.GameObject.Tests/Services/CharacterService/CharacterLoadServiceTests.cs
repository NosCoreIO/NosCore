//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Tests.Services.BattleService;
using NosCore.Database.Mapping;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;
using NosCore.Algorithm.HpService;
using NosCore.Algorithm.MpService;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Ticks;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.BattleService.StandingCards;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.SkillService;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Tests.Shared;
using SpecLight;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.CharacterService
{
    [TestClass]
    public class CharacterLoadServiceTests
    {
        private static readonly PropertyInfo[] Columns = typeof(CharacterDto)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.SetMethod?.IsPublic == true)
            .ToArray();

        private const short StoryQuest = 900;

        private TestWorld World;
        private ClientSession Session;
        private CharacterDto Stored;
        private CharacterDto? Saved;
        private IDao<CharacterQuestDto, Guid> _quests;
        private IDao<CharacterQuestObjectiveDto, Guid> _objectives;
        private Mock<IStaticBuffService> _staticBuffs;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Session = World.SignInAgain(Session);

            World.Inject(Dao<Database.Entities.Title, TitleDto, Guid>());
            _quests = Dao<Database.Entities.CharacterQuest, CharacterQuestDto, Guid>();
            _objectives = Dao<Database.Entities.CharacterQuestObjective, CharacterQuestObjectiveDto, Guid>();
            World.Inject(_quests);
            World.Inject(_objectives);
            World.Inject(Dao<Database.Entities.Respawn, RespawnDto, long>());
            World.Freeze<Mock<IMinilandService>>().Setup(s => s.GetMiniland(It.IsAny<long>()))
                .Returns(new GameObject.Services.MinilandService.Miniland());
            _staticBuffs = World.Freeze<Mock<IStaticBuffService>>();
            _staticBuffs.Setup(s => s.SaveAsync(It.IsAny<PlayerComponentBundle>())).ReturnsAsync(true);
            World.Freeze<Mock<ISkillService>>().Setup(s => s.SaveAsync(It.IsAny<PlayerComponentBundle>())).ReturnsAsync(true);
            var mates = World.Freeze<Mock<IMateService>>();
            mates.Setup(s => s.LoadAsync(It.IsAny<long>(), It.IsAny<Inventory>(), It.IsAny<int>())).ReturnsAsync(new List<Mate>());
            mates.Setup(s => s.SaveAsync(It.IsAny<long>(), It.IsAny<IEnumerable<Mate>>())).ReturnsAsync(true);
        }

        [TestMethod]
        public async Task ACharacterSavedInsideAWallComesBackBesideIt()
        {
            await new Spec("A character saved inside a wall comes back on the open ground beside it")
                .GivenAsync(ACharacterSavedInsideAWall)
                .WhenAsync(LoadingAndSavingIt)
                .Then(TheyShouldStandAt_And_, (short)4, (short)6)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EveryColumnSurvivesALoadAndASave()
        {
            await new Spec("Every column of a character row comes back unchanged after a load and a save, but for when they were last online")
                .GivenAsync(ACharacterWithEveryColumnSet)
                .WhenAsync(LoadingAndSavingIt)
                .Then(TheStoredRowShouldBeUnchangedExceptFor_, new[] { nameof(CharacterDto.LastOnlineAt) })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AModeratorIsShownWithTheSupportTagInTheirOwnLanguage()
        {
            Session.Account.Authority = AuthorityType.Moderator;
            Session.Account.Language = RegionType.FR;

            var player = await LoadAsync();

            // The test localizer answers with the key and the language.
            Assert.AreEqual("[SUPPORTFR]", player.NamePrefix);
            Assert.AreEqual($"[SUPPORTFR]{player.Name}", player.GenerateIn().Name);
        }

        [TestMethod]
        public async Task APlayerIsShownWithoutATag()
        {
            var player = await LoadAsync();

            Assert.AreEqual(string.Empty, player.NamePrefix);
            Assert.AreEqual(player.Name, player.GenerateIn().Name);
        }

        [TestMethod]
        public async Task SavedQuestsComeBackWithTheirProgress()
        {
            var questId = Guid.NewGuid();
            await StoreQuestAsync(questId, 1000, completed: false);
            await _objectives.TryInsertOrUpdateAsync(new CharacterQuestObjectiveDto
            {
                Id = Guid.NewGuid(), CharacterQuestId = questId, QuestObjectiveId = KillObjective, Count = 3, RolledAmount = 7
            }).OrThrowAsync();

            var player = await LoadAsync();

            var quest = player.Quests[questId];
            Assert.AreEqual((short)1000, quest.QuestId);
            Assert.AreEqual(3, quest.ObjectiveProgress[KillObjective]);
            Assert.AreEqual(7, quest.RolledAmounts[KillObjective]);
            Assert.AreEqual(1, quest.Quest.QuestObjectives.Count);
        }

        [TestMethod]
        public async Task TheMapLeavesACharacterAloneWhileItIsStillLoading()
        {
            var cards = World.Freeze<Mock<IStandingCardService>>();
            var upkeep = World.Create<PlayerUpkeepTick>();
            _staticBuffs.Setup(s => s.LoadAsync(It.IsAny<PlayerComponentBundle>()))
                .Returns((PlayerComponentBundle player) => upkeep.TickAsync(player.MapInstance, World.Clock.GetCurrentInstant()));

            await LoadAsync();

            _staticBuffs.Verify(s => s.LoadAsync(It.IsAny<PlayerComponentBundle>()), Times.Once());
            cards.Verify(s => s.RefreshAsync(It.IsAny<PlayerComponentBundle>()), Times.Never());
        }

        [TestMethod]
        public async Task ALoadThatFailsHalfwayLeavesTheStoredCharacterAsItWas()
        {
            var questId = Guid.NewGuid();
            await StoreQuestAsync(questId, 1000, completed: false);
            World.Freeze<Mock<ISkillService>>().Setup(s => s.LoadSkill(It.IsAny<PlayerComponentBundle>()))
                .ThrowsAsync(new TimeoutException());
            World.UseReal<GameObject.Services.SaveService.ISaveService, GameObject.Services.SaveService.SaveService>();

            await Assert.ThrowsExactlyAsync<TimeoutException>(LoadAsync);
            await World.Create<SaveDisconnectHandler>().HandleDisconnectAsync(Session);

            Assert.IsFalse(Session.HasPlayerEntity);
            Assert.IsNotNull(await _quests.FirstOrDefaultAsync(q => q.Id == questId));
        }

        [TestMethod]
        public async Task AnObjectiveWithNoRolledAmountKeepsTheDataAmount()
        {
            var questId = Guid.NewGuid();
            await StoreQuestAsync(questId, 1000, completed: false);
            await _objectives.TryInsertOrUpdateAsync(new CharacterQuestObjectiveDto
            {
                Id = Guid.NewGuid(), CharacterQuestId = questId, QuestObjectiveId = KillObjective, Count = 2
            }).OrThrowAsync();

            var player = await LoadAsync();

            Assert.IsEmpty(player.Quests[questId].RolledAmounts);
            Assert.AreEqual(2, player.Quests[questId].ObjectiveProgress[KillObjective]);
        }

        [TestMethod]
        public async Task OpenQuestsTakeTheirWindowSlotsInQuestOrder()
        {
            var second = Guid.NewGuid();
            var first = Guid.NewGuid();
            var side = Guid.NewGuid();
            var done = Guid.NewGuid();
            await StoreQuestAsync(second, 1001, completed: false);
            await StoreQuestAsync(first, 1000, completed: false);
            await StoreQuestAsync(side, 2000, completed: false);
            await StoreQuestAsync(done, 1002, completed: true);

            var player = await LoadAsync();

            Assert.AreEqual((byte)0, player.Quests[first].Slot);
            Assert.AreEqual((byte)1, player.Quests[second].Slot);
            Assert.AreEqual((byte)(CharacterQuest.StorySlot + 1), player.Quests[side].Slot, "a secondary quest sits after the story slot");
            Assert.IsTrue(player.Quests.ContainsKey(done), "a finished quest is kept so it is not offered again");
        }

        [TestMethod]
        public async Task AStoryQuestComesBackInTheStorySlot()
        {
            var story = Guid.NewGuid();
            var other = Guid.NewGuid();
            await StoreQuestAsync(story, StoryQuest, completed: false);
            await StoreQuestAsync(other, 1000, completed: false);

            var player = await LoadAsync();

            Assert.AreEqual(CharacterQuest.StorySlot, player.Quests[story].Slot);
            Assert.AreEqual((byte)0, player.Quests[other].Slot);
        }

        [TestMethod]
        public async Task AQuestTheDataNoLongerHasStopsTheLoad()
        {
            await StoreQuestAsync(Guid.NewGuid(), 4242, completed: false);

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(LoadAsync);
        }

        [TestMethod]
        public async Task HpAndMpThatAPassiveSkillAddsSurviveARelog()
        {
            var vitals = await StoreFullVitalsAsync(MaxHpAndMpBonus);
            var training = new SkillDto { SkillVNum = PassiveSkillVNum, SkillType = 0 };
            World.Freeze<Mock<ISkillService>>().Setup(s => s.LoadSkill(It.IsAny<PlayerComponentBundle>()))
                .Callback<PlayerComponentBundle>(p => p.Skills[PassiveSkillVNum] =
                    new CharacterSkill { SkillVNum = PassiveSkillVNum, Skill = training })
                .Returns(Task.CompletedTask);
            UseRealVitality(new List<BuffInstance>(), Bonus(b => b.SkillVNum = PassiveSkillVNum));

            var player = await LoadAsync();

            Assert.AreEqual(vitals, (player.Hp, player.Mp));
            Assert.AreEqual(vitals, (player.MaxHp, player.MaxMp));
        }

        [TestMethod]
        public async Task HpAndMpThatALastingBuffAddsSurviveARelog()
        {
            var vitals = await StoreFullVitalsAsync(MaxHpAndMpBonus);
            var buffs = new List<BuffInstance>();
            _staticBuffs.Setup(s => s.LoadAsync(It.IsAny<PlayerComponentBundle>()))
                .Callback(() => buffs.Add(new BuffInstance(LastingCardId, BuffType.Good, null, Instant.MinValue,
                    Instant.MaxValue, Bonus(b => b.CardId = LastingCardId), Static: true)))
                .Returns(Task.CompletedTask);
            UseRealVitality(buffs);

            var player = await LoadAsync();

            Assert.AreEqual(vitals, (player.Hp, player.Mp));
        }

        [TestMethod]
        public async Task HpAndMpAboveTheMaximumAreBroughtDownToIt()
        {
            var vitals = await StoreFullVitalsAsync(MaxHpAndMpBonus);
            UseRealVitality(new List<BuffInstance>());

            var player = await LoadAsync();

            Assert.AreEqual((vitals.Hp - MaxHpAndMpBonus, vitals.Mp - MaxHpAndMpBonus), (player.Hp, player.Mp));
        }

        private const int MaxHpAndMpBonus = 1000;
        private const short PassiveSkillVNum = 21;
        private const short LastingCardId = 121;

        private static BCardDto[] Bonus(Action<BCardDto> source) =>
        [
            Line(BCardEffect.MaxHpmpMaximumHpIncreased, source),
            Line(BCardEffect.MaxHpmpMaximumMpIncreased, source),
        ];

        private static BCardDto Line(BCardEffect effect, Action<BCardDto> source)
        {
            var line = new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = MaxHpAndMpBonus };
            source(line);
            return line;
        }

        // Saved at full HP and MP with the bonus counted in.
        private async Task<(int Hp, int Mp)> StoreFullVitalsAsync(int bonus)
        {
            var row = await OwnRowAsync();
            row.Hp = (int)new HpService().GetHp(row.Class, row.Level) + bonus;
            row.Mp = (int)new MpService().GetMp(row.Class, row.Level) + bonus;
            await World.CharacterDao.TryInsertOrUpdateAsync(row).OrThrowAsync();
            return (row.Hp, row.Mp);
        }

        private void UseRealVitality(List<BuffInstance> activeBuffs, params BCardDto[] skillBCards)
        {
            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(activeBuffs);
            var equipment = new EquipmentStatsService(new CardCatalog([], [], []), new EquipmentSetCatalog([], [], [], []),
                new GameObject.Services.SpecialistCardService.SpecialistCardService(
                    new Algorithm.SpecialistPointService.SpecialistPointService()),
                new Algorithm.SpPerfectionService.SpPerfectionService(), RuneMock.Effects(), ShellMock.Upgrades());
            World.Inject<IVitalityService>(new VitalityService(new HpService(), new MpService(),
                Effects.Lasting(equipment, new PassiveSkillService(new NpcCombatCatalog([], [], skillBCards.ToList(), [], []))), buffs.Object));
        }

        private static readonly Guid KillObjective = Guid.NewGuid();

        private async Task StoreQuestAsync(Guid id, short questId, bool completed)
        {
            await _quests.TryInsertOrUpdateAsync(new CharacterQuestDto
            {
                Id = id,
                CharacterId = (await OwnRowAsync()).CharacterId,
                QuestId = questId,
                CompletedOn = completed ? World.Clock.GetCurrentInstant() : null,
            }).OrThrowAsync();
        }

        private async Task<CharacterDto> OwnRowAsync() =>
            (await World.CharacterDao.FirstOrDefaultAsync(c => c.AccountId == Session.Account.AccountId)).NotNull();

        private async Task<PlayerComponentBundle> LoadAsync()
        {
            World.Inject(new List<ScriptDto> { new() { StepType = "quest", Argument1 = StoryQuest } });
            World.Inject<IQuestCatalog>(new QuestCatalog(
                [
                    new QuestDto { QuestId = 1000 },
                    new QuestDto { QuestId = 1001 },
                    new QuestDto { QuestId = 1002 },
                    new QuestDto { QuestId = StoryQuest },
                    new QuestDto { QuestId = 2000, IsSecondary = true },
                ],
                [new QuestObjectiveDto { QuestObjectiveId = KillObjective, QuestId = 1000 }],
                new NpcTalkButtonCatalog([])));
            return await World.Create<CharacterLoadService>().LoadAsync(Session, await OwnRowAsync());
        }

        private async Task ACharacterWithEveryColumnSet()
        {
            Stored = new CharacterDto { Name = string.Empty };
            var next = 2;
            foreach (var column in Columns)
            {
                column.SetValue(Stored, NonDefault(column, ref next));
            }

            Stored.CharacterId = 1000;
            Stored.AccountId = Session.Account.AccountId;
            Stored.ServerId = (byte)World.WorldConfiguration.Value.ServerId;
            Stored.Slot = 2;
            Stored.MapId = TestWorld.ShopMapId;
            Stored.Hp = 1;
            Stored.Mp = 1;
            var script = new ScriptDto { Id = Guid.NewGuid() };
            Stored.CurrentScriptId = script.Id;
            await World.CharacterDao.TryInsertOrUpdateAsync(Stored).OrThrowAsync();

            World.Freeze<Mock<IDao<ScriptDto, Guid>>>()
                .Setup(s => s.FirstOrDefaultAsync(It.IsAny<Expression<Func<ScriptDto, bool>>>()))
                .ReturnsAsync(script);
        }

        private async Task ACharacterSavedInsideAWall()
        {
            const byte side = 10;
            World.GetBaseMap(TestWorld.TestMapId).Map.Data =
                [side, 0, side, 0, .. Enumerable.Range(0, side * side).Select(i => i / side < 6 ? (byte)1 : (byte)0)];
            await ACharacterWithEveryColumnSet();
            (Stored.MapId, Stored.MapX, Stored.MapY) = (TestWorld.TestMapId, 5, 5);
            Assert.IsNotNull(await World.CharacterDao.TryInsertOrUpdateAsync(Stored));
        }

        private void TheyShouldStandAt_And_(short x, short y) =>
            Assert.AreEqual((x, y), (Saved.NotNull().MapX, Saved.NotNull().MapY));

        private async Task LoadingAndSavingIt()
        {
            var row = (await World.CharacterDao.FirstOrDefaultAsync(c => c.CharacterId == Stored.CharacterId)).NotNull();
            await World.Create<CharacterLoadService>().LoadAsync(Session, row);
            Assert.IsTrue(await World.Create<GameObject.Services.SaveService.SaveService>().SaveAsync(Session));
            Saved = await World.CharacterDao.FirstOrDefaultAsync(c => c.CharacterId == Stored.CharacterId);
        }

        private void TheStoredRowShouldBeUnchangedExceptFor_(string[] excluded)
        {
            var saved = Saved.NotNull();
            var dropped = Columns
                .Where(c => !excluded.Contains(c.Name) && !Equals(c.GetValue(Stored), c.GetValue(saved)))
                .Select(c => $"{c.Name}: stored {c.GetValue(Stored)}, saved {c.GetValue(saved)}")
                .ToList();
            Assert.IsEmpty(dropped, string.Join(Environment.NewLine, dropped));
        }

        private static object NonDefault(PropertyInfo column, ref int next)
        {
            var type = Nullable.GetUnderlyingType(column.PropertyType) ?? column.PropertyType;
            if (type.IsEnum)
            {
                return Enum.GetValues(type).Cast<object>().First(v => Convert.ToInt64(v) != 0);
            }

            return type switch
            {
                _ when type == typeof(bool) => true,
                _ when type == typeof(byte) => (byte)next++,
                _ when type == typeof(short) => (short)next++,
                _ when type == typeof(int) => next++,
                _ when type == typeof(long) => (long)next++,
                _ when type == typeof(string) => column.Name,
                _ when type == typeof(Guid) => Guid.NewGuid(),
                _ when type == typeof(Instant) => Instant.FromUnixTimeSeconds(next++),
                _ => throw new NotSupportedException($"Give {column.Name} ({type.Name}) a value here.")
            };
        }

        private IDao<TDto, TPk> Dao<TEntity, TDto, TPk>() where TEntity : class where TPk : struct =>
            new Dao<TEntity, TDto, TPk>(NullLogger<Dao<TEntity, TDto, TPk>>.Instance, TestLocalizers.DaoLog, World.DbContextBuilder, (IDaoMapper<TEntity, TDto>)(object)EntityMapper.Instance);
    }
}
