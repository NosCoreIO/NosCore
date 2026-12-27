//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Interaction;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Ecs;
using Moq;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Miniland;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.Quicklist;
using NosCore.Packets.ServerPackets.Relations;
using NosCore.Packets.ServerPackets.Specialists;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.InterChannelCommunication.Hubs.BlacklistHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ChannelService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Data.StaticEntities;
using NosCore.Packets.ServerPackets.Quest;
using NosCore.GameObject.Services.SkillService;
using NosCore.PacketHandlers.Game;
using NosCore.Packets.ClientPackets.CharacterSelectionScreen;
using NosCore.Packets.Interfaces;
using NosCore.Tests.Shared;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Shared.Enumerations;
using System.Linq;
using SpecLight;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Services.CharacterRankingService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.WorldEntryService;
using NosCore.Shared.I18N;

namespace NosCore.PacketHandlers.Tests.Game
{
    [TestClass]
    public class GameStartPacketHandlerTests
    {
        private TestWorld World;
        private GameStartPacketHandler Handler;
        private ClientSession Session;
        private Mock<IMapChangeService> MapChangeService;
        private Mock<IChannelService> ChannelService;
        private Mock<IBuffService> BuffService;
        private Mock<IStoryScriptService> StoryScriptService;
        private Mock<IRespawnService> RespawnService;
        private Mock<ILogger<QuestScriptStep>> Logger;
        private Mock<IMinilandRegistry> Minilands;
        private Mock<IMailHub> Mails;
        private TaskCompletionSource ScriptRun;
        private Task GameStart;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync(isLoadingIn: true);

            MapChangeService = World.Freeze<Mock<IMapChangeService>>();
            ChannelService = World.Freeze<Mock<IChannelService>>();
            World.Freeze<Mock<ISkillService>>();
            BuffService = World.Freeze<Mock<IBuffService>>();
            StoryScriptService = World.Freeze<Mock<IStoryScriptService>>();
            RespawnService = World.Freeze<Mock<IRespawnService>>();
            Logger = World.Freeze<Mock<ILogger<QuestScriptStep>>>();
            Minilands = World.Freeze<Mock<IMinilandRegistry>>();
            Mails = World.Freeze<Mock<IMailHub>>();
            World.Freeze<Mock<IFriendHub>>().Setup(s => s.GetFriendsAsync(It.IsAny<long>()))
                .ReturnsAsync(new List<CharacterRelationStatus>());
            World.Freeze<Mock<IBlacklistHub>>().Setup(s => s.GetBlacklistedAsync(It.IsAny<long>()))
                .ReturnsAsync(new List<CharacterRelationStatus>());
            Mails.Setup(s => s.GetMails(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<bool>()))
                .ReturnsAsync(new List<MailData>());
            World.Inject(new List<QuestDto> { new() { QuestId = 1 }, new() { QuestId = 6042 } });
            World.UseReal<ICharacterRankingService, CharacterRankingService>()
                .UseReal<IPartnerSkillCatalog, PartnerSkillCatalog>()
                .UseReal<IExpiredItemService, ExpiredItemService>();

            World.Inject<IEnumerable<IWorldEntryStep>>(EveryWorldEntryStep());
            Handler = World.Create<GameStartPacketHandler>();
        }

        private List<IWorldEntryStep> EveryWorldEntryStep()
        {
            var create = typeof(TestWorld).GetMethod(nameof(TestWorld.Create)).NotNull();
            return typeof(IWorldEntryStep).Assembly.GetTypes()
                .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IWorldEntryStep).IsAssignableFrom(t))
                .Select(t => (IWorldEntryStep)create.MakeGenericMethod(t).Invoke(World, null).NotNull())
                .ToList();
        }

        [TestMethod]
        public async Task AFreshCharacterReceivesTheWorldEntryPacketsInOrder()
        {
            CharacterIsReadyToStart();
            Session.LastPackets.Clear();

            await ExecutingGameStart();

            CollectionAssert.AreEqual(new[]
            {
                typeof(TitPacket), typeof(SpPacket), typeof(RsfiPacket), typeof(QstlistPacket),
                typeof(SqstPacket), typeof(SqstPacket), typeof(SqstPacket), typeof(SqstPacket), typeof(SqstPacket),
                typeof(SqstPacket), typeof(SqstPacket),
                typeof(FdPacket), typeof(StatPacket),
                typeof(ExtsPacket),
                typeof(TwkPacket),
                typeof(FsPacket),
                typeof(PclearPacket), typeof(ScPStcPacket), typeof(PinitPacket),
                typeof(InvPacket), typeof(InvPacket), typeof(InvPacket), typeof(InvPacket),
                typeof(InvPacket), typeof(InvPacket), typeof(InvPacket), typeof(InvPacket), typeof(MlobjlstPacket),
                typeof(GoldPacket), typeof(CondPacket),
                typeof(SkiPacket), typeof(QSlotPacket), typeof(QSlotPacket),
                typeof(FinitPacket), typeof(BlinitPacket),
                typeof(ClinitPacket), typeof(FlinitPacket), typeof(KdlinitPacket), typeof(ScrPacket),
                typeof(TitlePacket), typeof(FishPacket),
                typeof(NowTimePacket),
            }, Session.LastPackets.Select(p => p?.GetType()).ToList());
        }

        [TestMethod]
        public async Task NewsThatArrivedMeanwhileFollowsTheMapAndTheListsSentOnEntering()
        {
            CharacterIsReadyToStart();
            var news = new BnPacket { BnNumber = 1, Message = "news" };
            await Session.SendPacketAsync(news);
            Session.LastPackets.Clear();

            using (await Session.PacketLock.AcquireAsync())
            {
                await ExecutingGameStart();
            }

            Assert.AreEqual(1, Session.LastPackets.Count(p => p == news));
            Assert.AreSame(news, Session.LastPackets.Last());
            Assert.IsTrue(Session.LastPackets.Any(p => p is FinitPacket));
        }

        [TestMethod]
        public async Task ACharacterWithEverythingToShowReceivesTheWorldEntryPacketsInOrder()
        {
            CharacterIsReadyToStart();
            await EverythingTheWorldEntryCanShowIsSetAsync();
            Session.LastPackets.Clear();

            await ExecutingGameStart();

            // A session keeps only its last 50 packets; the first ones are checked by the fresh character above.
            var expected = new[]
            {
                typeof(TitPacket), typeof(SpPacket), typeof(RsfiPacket), typeof(QstlistPacket),
                typeof(SqstPacket), typeof(SqstPacket), typeof(SqstPacket), typeof(SqstPacket), typeof(SqstPacket),
                typeof(SqstPacket), typeof(SqstPacket),
                typeof(ScriptPacket),
                typeof(FdPacket), typeof(StatPacket), typeof(SayiPacket),
                typeof(BnPacket), typeof(SayPacket),
                typeof(ExtsPacket),
                typeof(MlinfoPacket),
                typeof(TwkPacket),
                typeof(TargetPacket),
                typeof(FsPacket),
                typeof(PclearPacket), typeof(ScpPacket), typeof(ScPStcPacket), typeof(PinitPacket), typeof(PstPacket),
                typeof(GInfoPacket), typeof(FmiPacket), typeof(FmpPacket), typeof(GhisPacket),
                typeof(InvPacket), typeof(InvPacket), typeof(InvPacket), typeof(InvPacket),
                typeof(InvPacket), typeof(InvPacket), typeof(InvPacket), typeof(InvPacket), typeof(MlobjlstPacket),
                typeof(GoldPacket), typeof(CondPacket),
                typeof(SkiPacket), typeof(QSlotPacket), typeof(QSlotPacket),
                typeof(FinitPacket), typeof(BlinitPacket),
                typeof(ClinitPacket), typeof(FlinitPacket), typeof(KdlinitPacket), typeof(ScrPacket),
                typeof(PostPacket), typeof(PostPacket),
                typeof(TitlePacket), typeof(FishPacket),
                typeof(SayiPacket), typeof(SayiPacket),
                typeof(NowTimePacket),
            };
            var received = Session.LastPackets.Select(p => p?.GetType()).ToList();
            var kept = Math.Min(50, expected.Length);
            Assert.AreEqual(kept, received.Count);
            CollectionAssert.AreEqual(expected.TakeLast(kept).ToList(), received);
        }

        private async Task EverythingTheWorldEntryCanShowIsSetAsync()
        {
            var character = Session.Character;
            character.Script = new ScriptDto { Id = Guid.NewGuid(), ScriptId = 1, ScriptStepId = 10, StepType = "talk" };
            StoryScriptService.Setup(s => s.ResumeAsync(It.IsAny<PlayerComponentBundle>()))
                .Returns(() => Session.SendPacketAsync(new ScriptPacket { ScriptId = 1, ScriptStepId = 10 }));
            character.StaticBonusList.Add(new StaticBonusDto
            {
                CharacterId = character.CharacterId,
                StaticBonusType = StaticBonusType.BazaarMedalGold,
                DateEnd = World.Clock.GetCurrentInstant().Plus(NodaTime.Duration.FromDays(1)),
            });
            World.WorldConfiguration.Value.NoticeBoard = ["Rules: see the forum"];
            await World.Create<NosCore.GameObject.Services.PenaltyService.IPenaltyService>().GiveAsync(
                Session.Account.AccountId, PenaltyType.Warning, World.Clock.GetCurrentInstant(), "spam", "Moderator");
            Minilands.Setup(m => m.GetByCharacterId(character.CharacterId))
                .Returns(new NosCore.GameObject.Services.MinilandService.Miniland { MinilandPoint = 1500 });
            character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
            {
                QuestId = 1,
                Quest = new NosCore.GameObject.Services.QuestService.Quest { QuestId = 1, TargetMap = 1, QuestObjectives = [] }
            });
            CharacterHasAPetOut();
            CharacterIsInAFamily();
            Mails.Setup(s => s.GetMails(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<bool>()))
                .ReturnsAsync(new List<MailData>
                {
                    new() { MailId = 1, MailDto = new MailDto { MailId = 1, ReceiverId = character.CharacterId, ItemInstanceId = Guid.NewGuid() } },
                    new() { MailId = 2, MailDto = new MailDto { MailId = 2, ReceiverId = character.CharacterId } },
                });
        }

        [TestMethod]
        public async Task GameStartTellsAWarnedAccountHowManyWarningsItHas()
        {
            var penalties = World.Create<NosCore.GameObject.Services.PenaltyService.IPenaltyService>();
            await penalties.GiveAsync(Session.Account.AccountId, NosCore.Data.Enumerations.Interaction.PenaltyType.Warning,
                World.Clock.GetCurrentInstant(), "spam", "Moderator");
            CharacterIsReadyToStart();

            await ExecutingGameStart();

            Assert.AreEqual(1, Session.LastPackets.OfType<NosCore.Packets.ServerPackets.Chats.SayPacket>().Count(p => p.Type == NosCore.Packets.Enumerations.SayColorType.Red));
        }

        [TestMethod]
        public async Task GameStartSaysNothingToAnAccountWithoutWarnings()
        {
            CharacterIsReadyToStart();

            await ExecutingGameStart();

            Assert.IsFalse(Session.LastPackets.OfType<NosCore.Packets.ServerPackets.Chats.SayPacket>().Any(p => p.Type == NosCore.Packets.Enumerations.SayColorType.Red));
        }

        [TestMethod]
        public async Task GameStartStopsWhenTheConnectionClosesDuringTheMove()
        {
            CharacterIsReadyToStart();
            var character = Session.Character;
            var (map, x, y) = (character.MapInstance, character.MapX, character.MapY);
            ChannelService.Setup(s => s.TryMoveToHostAsync(Session, map, x, y))
                .Callback(() => Session.Life.TryFire(SessionTrigger.Close)).ReturnsAsync(false);

            await ExecutingGameStart();

            MapChangeShouldNotBeCalled();
            QuestScriptShouldNotRun();
        }

        [TestMethod]
        public async Task GameStartOnAMapAnotherChannelHostsStopsAfterTheMove()
        {
            await new Spec("Game start on a map another channel hosts stops after the move")
                .Given(CharacterIsReadyToStart)
                .And(AnotherChannelHostsTheMap)
                .WhenAsync(ExecutingGameStart)
                .Then(MapChangeShouldNotBeCalled)
                .And(QuestScriptShouldNotRun)
                .ExecuteAsync();
        }

        private void AnotherChannelHostsTheMap()
        {
            var character = Session.Character;
            var (map, x, y) = (character.MapInstance, character.MapX, character.MapY);
            ChannelService.Setup(s => s.TryMoveToHostAsync(Session, map, x, y)).ReturnsAsync(true);
        }

        private void QuestScriptShouldNotRun()
        {
            StoryScriptService.Verify(s => s.RunScriptAsync(It.IsAny<PlayerComponentBundle>()), Times.Never);
        }

        [TestMethod]
        public async Task GameStartTellsTheOwnerTheirMinilandPoints()
        {
            var characterId = Session.Character.CharacterId;
            Minilands.Setup(m => m.GetByCharacterId(characterId))
                .Returns(new NosCore.GameObject.Services.MinilandService.Miniland { MinilandPoint = 1500 });
            CharacterIsReadyToStart();

            await ExecutingGameStart();

            Assert.AreEqual(1500, Session.LastPackets.OfType<NosCore.Packets.ServerPackets.Miniland.MlinfoPacket>().Single().MinilandPoint);
        }

        [TestMethod]
        public async Task GameStartPinsTheConfiguredNoticeBoard()
        {
            World.WorldConfiguration.Value.NoticeBoard = ["Never give your password away", "Rules: see the forum"];
            CharacterIsReadyToStart();

            await ExecutingGameStart();

            var board = Session.LastPackets.OfType<BnPacket>().ToList();
            Assert.AreEqual(2, board.Count);
            PacketAssert.AreEqual(new BnPacket { BnNumber = 0, Message = "Never give your password away" }, board[0]);
            PacketAssert.AreEqual(new BnPacket { BnNumber = 1, Message = "Rules: see the forum" }, board[1]);
        }

        [TestMethod]
        public async Task GameStartSendsNoNoticeBoardWhenNoneIsConfigured()
        {
            World.WorldConfiguration.Value.NoticeBoard = [];
            CharacterIsReadyToStart();

            await ExecutingGameStart();

            Assert.IsFalse(Session.LastPackets.OfType<BnPacket>().Any());
            Assert.IsFalse(Session.LastPackets.OfType<NosCore.Packets.ServerPackets.Chats.SayPacket>().Any());
        }

        [TestMethod]
        public async Task GameStartShouldWaitForTheFirstQuestScript()
        {
            await new Spec("Game start should wait for the first quest script")
                .Given(CharacterIsReadyToStart)
                .And(CharacterHasNoScriptYet)
                .And(TheQuestScriptIsStillRunning)
                .When(StartingTheGame)
                .Then(GameStartShouldNotHaveFinished)
                .AndAsync(TheQuestScriptFinishesAsync)
                .AndAsync(GameStartShouldFinishAsync)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GameStartShouldLogAFailedQuestScriptAndCarryOn()
        {
            await new Spec("Game start should log a failed quest script and carry on")
                .Given(CharacterIsReadyToStart)
                .And(CharacterHasNoScriptYet)
                .And(TheQuestScriptFails)
                .WhenAsync(ExecutingGameStart)
                .Then(GameStartedShouldBeTrue)
                .And(AnErrorShouldBeLogged)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GameStartShouldCarryOnWhenTheStoryFailsToResume()
        {
            await new Spec("Game start should log a story that fails to resume and carry on")
                .Given(CharacterIsReadyToStart)
                .And(ResumingTheStoryFails)
                .WhenAsync(ExecutingGameStart)
                .Then(GameStartedShouldBeTrue)
                .And(AnErrorShouldBeLogged)
                .ExecuteAsync();
        }

        private void ResumingTheStoryFails()
        {
            Session.Character.Script = new ScriptDto { Id = Guid.NewGuid(), ScriptId = 1, ScriptStepId = 10, StepType = "talk" };
            StoryScriptService.Setup(s => s.ResumeAsync(It.IsAny<PlayerComponentBundle>()))
                .ThrowsAsync(new InvalidOperationException("reward not delivered"));
        }

        [TestMethod]
        public async Task GameStartWhenAlreadyStartedShouldDoNothing()
        {
            await new Spec("Game start when already started should do nothing")
                .Given(GameAlreadyStarted)
                .WhenAsync(ExecutingGameStart)
                .Then(MapChangeShouldNotBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GameStartWithoutSelectedCharacterShouldDoNothing()
        {
            await new Spec("Game start without selected character should do nothing")
                .Given(NoCharacterSelected)
                .WhenAsync(ExecutingGameStart)
                .Then(GameStartedShouldBeFalse)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GameStartWithValidCharacterShouldSetGameStartedFlag()
        {
            await new Spec("Game start with valid character should set game started flag")
                .Given(CharacterIsReadyToStart)
                .WhenAsync(ExecutingGameStart)
                .Then(GameStartedShouldBeTrue)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GameStartWithPositiveHpShouldCallMapChange()
        {
            await new Spec("Game start with positive HP should call map change")
                .Given(CharacterIsReadyToStart)
                .And(CharacterHasPositiveHp)
                .WhenAsync(ExecutingGameStart)
                .Then(MapChangeShouldBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GameStartShouldShowStaticBuffs()
        {
            await new Spec("Game start should show static buffs")
                .Given(CharacterIsReadyToStart)
                .WhenAsync(ExecutingGameStart)
                .Then(StaticBuffsShouldBeShown)
                .ExecuteAsync();
        }

        private void StaticBuffsShouldBeShown() =>
            BuffService.Verify(s => s.ShowStaticAsync(It.IsAny<PlayerComponentBundle>()), Times.Once);

        [TestMethod]
        public async Task GameStartFillsTheFishLogRightAfterTheTitles()
        {
            await new Spec("Game start fills the fish log right after the title list")
                .Given(CharacterIsReadyToStart)
                .WhenAsync(ExecutingGameStart)
                .Then(TheFishLogShouldFollowTheTitleList)
                .ExecuteAsync();
        }

        private void TheFishLogShouldFollowTheTitleList()
        {
            var packets = Session.LastPackets.ToList();
            var fishLog = packets.OfType<FishPacket>().Single();
            Assert.AreEqual(NosCore.Packets.Enumerations.FishPacketType.Login, fishLog.Type);
            Assert.IsInstanceOfType(packets[packets.IndexOf(fishLog) - 1], typeof(TitlePacket));
        }

        [TestMethod]
        public async Task GameStartSendsOneSkillListWithTheClassAttacksInOrder()
        {
            await new Spec("Game start sends one skill list with the class attacks in order")
                .Given(CharacterIsReadyToStart)
                .And(TheCharacterKnowsItsClassAttacks)
                .WhenAsync(ExecutingGameStart)
                .Then(TheSkillListShouldStartWithTheClassAttacks)
                .ExecuteAsync();
        }

        private static readonly SkillDto ClassAttack = new() { SkillVNum = 1525, SkillType = 1, Class = 4, CastId = 0 };
        private static readonly SkillDto ClassSecondAttack = new() { SkillVNum = 1529, SkillType = 1, Class = 4, CastId = 1 };

        private void TheCharacterKnowsItsClassAttacks()
        {
            Session.Character.Class = CharacterClassType.MartialArtist;
            foreach (var skill in new[] { ClassSecondAttack, ClassAttack })
            {
                Session.Character.Skills[skill.SkillVNum] = new CharacterSkill
                    { Id = Guid.NewGuid(), CharacterId = Session.Character.VisualId, SkillVNum = skill.SkillVNum, Skill = skill };
            }
        }

        private void TheSkillListShouldStartWithTheClassAttacks()
        {
            var lists = Session.LastPackets.OfType<SkiPacket>().ToList();
            Assert.AreEqual(1, lists.Count);
            Assert.AreEqual(ClassAttack.SkillVNum, lists[0].PrimarySkillVnum);
            Assert.AreEqual(ClassSecondAttack.SkillVNum, lists[0].SecondarySkillVnum);
        }

        [TestMethod]
        public async Task ACharacterStoredDeadComesBackAtItsSavePointBarelyAlive()
        {
            await new Spec("A character stored dead enters the world at its save point with 1 HP and 1 MP")
                .Given(CharacterIsReadyToStart)
                .And(CharacterHasZeroHp)
                .And(TheSavePointIsMap_At_, (short)1, (short)79, (short)116)
                .WhenAsync(ExecutingGameStart)
                .Then(TheCharacterShouldBeAliveWithOneHpAndMp)
                .And(TheCharacterShouldEnterMap_At_, (short)1, (short)79, (short)116)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACharacterStoredDeadInGlacernonComesBackAtItsCitadel()
        {
            await new Spec("A character stored dead in Glacernon enters the world where its side revives, not at its save point")
                .Given(CharacterIsReadyToStart)
                .And(CharacterHasZeroHp)
                .And(TheSavePointIsMap_At_, (short)1, (short)79, (short)116)
                .And(TheAngelsReviveAtMap_At_, (short)130, (short)39, (short)42)
                .WhenAsync(ExecutingGameStart)
                .Then(TheCharacterShouldBeAliveWithOneHpAndMp)
                .And(TheCharacterShouldEnterMap_At_, (short)130, (short)39, (short)42)
                .ExecuteAsync();
        }

        private void TheAngelsReviveAtMap_At_(short mapId, short x, short y)
        {
            RespawnService.Setup(s => s.ResolveRevivalMapTypeId(It.IsAny<PlayerComponentBundle>())).Returns(RespawnType.Act4Angel);
            RespawnService.Setup(s => s.GetRespawnLocation(It.IsAny<PlayerComponentBundle>(), RespawnType.Act4Angel))
                .Returns((mapId, x, y));
        }

        private void TheSavePointIsMap_At_(short mapId, short x, short y) =>
            RespawnService.Setup(s => s.GetRespawnLocation(It.IsAny<PlayerComponentBundle>(), It.IsAny<RespawnType?>()))
                .Returns((mapId, x, y));

        private void TheCharacterShouldBeAliveWithOneHpAndMp()
        {
            Assert.IsTrue(Session.Character.IsAlive);
            Assert.AreEqual((1, 1), (Session.Character.Hp, Session.Character.Mp));
        }

        private void TheCharacterShouldEnterMap_At_(short mapId, short x, short y) =>
            MapChangeService.Verify(s => s.ChangeMapAsync(Session, mapId, x, y), Times.Once);

        private void CharacterHasNoScriptYet() => Session.Character.Script = null;

        private void TheQuestScriptIsStillRunning()
        {
            ScriptRun = new TaskCompletionSource();
            StoryScriptService.Setup(s => s.RunScriptAsync(It.IsAny<PlayerComponentBundle>())).Returns(ScriptRun.Task);
        }

        private void TheQuestScriptFails() =>
            StoryScriptService.Setup(s => s.RunScriptAsync(It.IsAny<PlayerComponentBundle>()))
                .ThrowsAsync(new InvalidOperationException("script data missing"));

        private void StartingTheGame() => GameStart = Handler.ExecuteAsync(new GameStartPacket(), Session);

        private void GameStartShouldNotHaveFinished() => Assert.IsFalse(GameStart.IsCompleted);

        private Task TheQuestScriptFinishesAsync()
        {
            ScriptRun.SetResult();
            return Task.CompletedTask;
        }

        private async Task GameStartShouldFinishAsync()
        {
            await GameStart.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.IsTrue(Session.IsInGame);
        }

        private void AnErrorShouldBeLogged() =>
            Logger.Verify(o => o.Log(
                    LogLevel.Error,
                    It.IsAny<EventId>(),
                    It.IsAny<It.IsAnyType>(),
                    It.IsAny<InvalidOperationException>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
                Times.Once);

        private void GameAlreadyStarted()
        {
            Session.Life.TryFire(SessionTrigger.StartGame);
        }

        private void NoCharacterSelected()
        {
            Session = World.SignInAgain(Session);
        }

        private void CharacterIsReadyToStart()
        {
            Session.Character.Quests = new ConcurrentDictionary<Guid, CharacterQuest>();
        }

        [TestMethod]
        public async Task GameStartTellsTheClientWhichQuestsAreDone()
        {
            await new Spec("Game start tells the client which quests are done")
                .Given(CharacterIsReadyToStart)
                .And(QuestIsDone_, 6041)
                .WhenAsync(ExecutingGameStart)
                .Then(EveryQuestBlockShouldBeSentWithOnlyQuest_Marked, 6041)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GameStartPointsOnlyAtPlacesOfQuestsStillToMeet()
        {
            await new Spec("Game start points only at places of quests still to meet")
                .Given(CharacterIsReadyToStart)
                .And(QuestWaitsForItsReward_, 6041)
                .And(QuestWithoutAPlaceIsRunning_, 6043)
                .And(QuestIsRunning_, 6042)
                .WhenAsync(ExecutingGameStart)
                .Then(TheArrowPointsOnlyAt_, 6042)
                .ExecuteAsync();
        }

        private void QuestWaitsForItsReward_(int questId) => AddQuest(questId, NodaTime.Instant.FromUnixTimeSeconds(0));

        private void QuestIsRunning_(int questId) => AddQuest(questId, null);

        private void QuestWithoutAPlaceIsRunning_(int questId) => AddQuest(questId, null, null);

        private void AddQuest(int questId, NodaTime.Instant? objectivesCompletedOn, short? targetMap = 1) =>
            Session.Character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
            {
                QuestId = (short)questId,
                ObjectivesCompletedOn = objectivesCompletedOn,
                Quest = new NosCore.GameObject.Services.QuestService.Quest
                {
                    QuestId = (short)questId, TargetMap = targetMap, TargetX = 10, TargetY = 20, QuestObjectives = []
                }
            });

        private void TheArrowPointsOnlyAt_(int questId) =>
            Assert.AreEqual((short)questId, Session.LastPackets.OfType<TargetPacket>().Single().QuestId);

        private void QuestIsDone_(int questId) =>
            Session.Character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
            {
                QuestId = (short)questId,
                CompletedOn = NodaTime.Instant.FromUnixTimeSeconds(0),
                Quest = new NosCore.GameObject.Services.QuestService.Quest { QuestId = (short)questId, QuestObjectives = [] }
            });

        private void EveryQuestBlockShouldBeSentWithOnlyQuest_Marked(int questId)
        {
            var blocks = Session.LastPackets.OfType<SqstPacket>().ToList();
            CollectionAssert.AreEqual(new byte[] { 0, 1, 2, 3, 4, 5, 6 }, blocks.Select(b => b.Type).ToList());
            Assert.AreEqual(SqstPacket.FromCompletedQuests(4, [questId]).Bitmap, blocks[4].Bitmap);
            Assert.IsTrue(blocks.Where(b => b.Type != 4).All(b => b.Bitmap == new string('0', 250)));
        }

        private void CharacterHasPositiveHp()
        {
            Session.Character.Hp = 100;
        }

        private void CharacterHasZeroHp()
        {
            Session.Character.Hp = 0;
            Session.Character.IsAlive = false;
        }

        private async Task ExecutingGameStart()
        {
            await Handler.ExecuteAsync(new GameStartPacket(), Session);
        }

        [TestMethod]
        public async Task GameStartListsThePetInThePartyPanel()
        {
            await new Spec("The login pinit carries the pet that is out")
                .Given(CharacterIsReadyToStart)
                .And(CharacterHasAPetOut)
                .WhenAsync(ExecutingGameStart)
                .Then(ThePartyPanelShouldListThePet)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GameStartShowsAFamilyMemberTheHistory()
        {
            await new Spec("A family member logging in sees the family history")
                .Given(CharacterIsReadyToStart)
                .And(CharacterIsInAFamily)
                .WhenAsync(ExecutingGameStart)
                .Then(TheHistoryShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GameStartWithoutAFamilySendsNoHistory()
        {
            await new Spec("A character without a family gets no history")
                .Given(CharacterIsReadyToStart)
                .WhenAsync(ExecutingGameStart)
                .Then(NoHistoryShouldBeSent)
                .ExecuteAsync();
        }

        private void CharacterIsInAFamily() => Session.Character.Family = new NosCore.GameObject.Services.FamilyService.Family
        {
            FamilyId = 1,
            Name = "Testers",
            Members = new List<FamilyCharacterDto>
            {
                new() { FamilyId = 1, CharacterId = Session.Character.CharacterId, Authority = FamilyAuthority.Head }
            }
        };

        private void TheHistoryShouldBeSent() => Assert.IsTrue(Session.LastPackets.Any(p => p is GhisPacket));

        private void NoHistoryShouldBeSent() => Assert.IsFalse(Session.LastPackets.Any(p => p is GhisPacket));

        private Mate _pet;

        private void CharacterHasAPetOut()
        {
            _pet = TestMates.Pet(Session.Character.CharacterId);
            Session.Character.Mates[_pet.MateTransportId] = _pet;
        }

        private void ThePartyPanelShouldListThePet()
        {
            var pinit = Session.LastPackets.OfType<PinitPacket>().Last();
            Assert.IsTrue(pinit.PinitSubPackets.NotNull().Any(s => s.NotNull().VisualType == VisualType.Npc && s.NotNull().VisualId == _pet.MateTransportId));
        }

        private void GameStartedShouldBeFalse()
        {
            Assert.IsFalse(Session.IsInGame);
        }

        private void GameStartedShouldBeTrue()
        {
            Assert.IsTrue(Session.IsInGame);
        }

        private void MapChangeShouldNotBeCalled()
        {
            MapChangeService.Verify(x => x.ChangeMapAsync(It.IsAny<ClientSession>()), Times.Never);
        }

        private void MapChangeShouldBeCalled()
        {
            MapChangeService.Verify(x => x.ChangeMapAsync(It.IsAny<ClientSession>()), Times.Once);
        }
    }
}
