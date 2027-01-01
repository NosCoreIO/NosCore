//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ArenaService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Tests.Services.ArenaService;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Nrun
{
    [TestClass]
    public class GoToArenaHandlerTests
    {
        private const short ArenaDialog = 11;
        private const short MarketDialog = 9;

        private TestWorld World;
        private ClientSession _session;
        private Mock<IMapChangeService> _mapChangeService;
        private MapInstance _arena;
        private GoToArenaHandler _handler;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            Assert.IsTrue(MapChangeService.MovePlayer(_session, World.GetBaseMap(0), World.GetBaseMap(1), 0, 0));
            _arena = World.GetBaseMap(0);
            _arena.Map = ArenaTestMap.Create();
            _arena.MapInstanceType = MapInstanceType.ArenaInstance;
            _mapChangeService = World.Freeze<Mock<IMapChangeService>>();
            World.Inject(new List<NpcTalkButtonDto>
            {
                new() { NpcTalkButtonId = Guid.NewGuid(), DialogId = ArenaDialog, Runner = NrunRunnerType.GoToArena, Argument = 0 },
                new() { NpcTalkButtonId = Guid.NewGuid(), DialogId = ArenaDialog, Runner = NrunRunnerType.GoToArena, Argument = 1 },
            });
            World.UseReal<INpcTalkButtonCatalog, NpcTalkButtonCatalog>();
            World.UseReal<IArenaEntryService, ArenaEntryService>();
            _handler = World.Create<GoToArenaHandler>();
            var mapId = _session.Character.MapInstance.Map.MapId;
            _session.Character.MapInstance.LoadNpcs(
                new List<MapNpcDto>
                {
                    new() { MapNpcId = 100, MapId = mapId, VNum = 1, Dialog = ArenaDialog },
                    new() { MapNpcId = 101, MapId = mapId, VNum = 1, Dialog = MarketDialog },
                },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { new() { NpcMonsterVNum = 1 } }));
            _session.Character.LastPortal = World.Clock.GetCurrentInstant() - NodaTime.Duration.FromSeconds(10);
            var arenaMaster = _session.Character.MapInstance.GetNpcById(100).NotNull();
            _session.Character.PositionX = arenaMaster.PositionX;
            _session.Character.PositionY = arenaMaster.PositionY;
        }

        [TestMethod]
        public async Task RunnerPropertyMatchesGoToArena()
        {
            await new Spec("GoToArenaHandler declares NrunRunnerType.GoToArena")
                .Then(RunnerShouldBeGoToArena)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EnteringTheArenaCostsFiveHundredGold()
        {
            await new Spec("The individual arena takes 500 gold and drops the player on its floor")
                .Given(CharacterGoldIs_, 10_000L)
                .WhenAsync(ThePlayerConfirmsArenaType_, (short)0)
                .Then(CharacterGoldShouldBe_, 9_500L)
                .And(ThePlayerShouldBeSentToTheArena)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheNpcAsksForTheFeeBeforeTakingIt()
        {
            await new Spec("Talking to the NPC asks whether to pay the 500 gold fee and charges nothing yet")
                .Given(CharacterGoldIs_, 10_000L)
                .WhenAsync(TheNpcIsAskedForArenaType_, (short)0)
                .Then(CharacterGoldShouldBe_, 10_000L)
                .And(NoMapChangeShouldHaveBeenInvoked)
                .And(TheyShouldBeAskedToPay_, 500L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NoEntryFromInsideAnInstance()
        {
            await new Spec("A player already inside an instance cannot pay into the arena")
                .Given(CharacterGoldIs_, 10_000L)
                .And(ThePlayerIsInsideAnInstance)
                .WhenAsync(TheNpcIsAskedForArenaType_, (short)0)
                .Then(CharacterGoldShouldBe_, 10_000L)
                .And(NoMapChangeShouldHaveBeenInvoked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NotEnoughGoldKeepsThePlayerOut()
        {
            await new Spec("Without 500 gold the player is told so and stays where they are")
                .Given(CharacterGoldIs_, 499L)
                .WhenAsync(ThePlayerConfirmsArenaType_, (short)0)
                .Then(CharacterGoldShouldBe_, 499L)
                .And(NoMapChangeShouldHaveBeenInvoked)
                .And(TheyShouldBeTold_, Game18NConstString.NotEnoughGoldForReward)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFreshPortalBlocksTheEntry()
        {
            await new Spec("Within four seconds of changing map the player cannot enter yet")
                .Given(CharacterGoldIs_, 10_000L)
                .And(ThePlayerJustChangedMap)
                .WhenAsync(TheNpcIsAskedForArenaType_, (short)0)
                .Then(CharacterGoldShouldBe_, 10_000L)
                .And(NoMapChangeShouldHaveBeenInvoked)
                .And(TheyShouldBeTold_, Game18NConstString.WillMoveShortly)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnArenaThatIsNotLoadedIsIgnored()
        {
            await new Spec("The Family Arena is not loaded in this world, so nothing is charged")
                .Given(CharacterGoldIs_, 10_000L)
                .WhenAsync(TheNpcIsAskedForArenaType_, (short)1)
                .Then(CharacterGoldShouldBe_, 10_000L)
                .And(NoMapChangeShouldHaveBeenInvoked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANonNpcTargetIsIgnored()
        {
            await new Spec("Only an NPC can send the player to the arena")
                .Given(CharacterGoldIs_, 10_000L)
                .WhenAsync(ArenaTypeZeroIsAskedOfANonNpc)
                .Then(CharacterGoldShouldBe_, 10_000L)
                .And(NoMapChangeShouldHaveBeenInvoked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnNpcWithoutTheArenaLineSendsNobody()
        {
            await new Spec("An NPC whose dialog has no arena line neither asks for the fee nor sends the player")
                .Given(CharacterGoldIs_, 10_000L)
                .WhenAsync(ThePlayerConfirmsArenaTypeWithTheMarketNpc_, (short)0)
                .Then(CharacterGoldShouldBe_, 10_000L)
                .And(NoMapChangeShouldHaveBeenInvoked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAnswerWithoutTheQuestionSendsNobody()
        {
            await new Spec("An arena answer that no NPC asked for neither charges nor sends the player")
                .Given(CharacterGoldIs_, 10_000L)
                .WhenAsync(AnswerWithoutBeingAsked)
                .Then(CharacterGoldShouldBe_, 10_000L)
                .And(NoMapChangeShouldHaveBeenInvoked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePvpNoticeArrivesOnceEvenWhenThePlayerStandsStill()
        {
            await EnterArenaAsync();
            World.Clock.AdvanceMilliseconds(3499);
            Assert.IsEmpty(PvpNotices());
            World.Clock.AdvanceMilliseconds(1);
            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player, VisualId = _session.Character.CharacterId,
                Type = SayColorType.Yellow, Message = Game18NConstString.PvpAvailable
            }, PvpNotices().Single());
            World.Clock.AdvanceSeconds(10);
            Assert.HasCount(1, PvpNotices());
        }

        [TestMethod]
        public async Task TheNoticeDoesNotWaitForAnUnrelatedPacketToFinish()
        {
            await EnterArenaAsync();
            using var handling = await _session.PacketLock.AcquireAsync();
            World.Clock.AdvanceMilliseconds(3500);
            Assert.HasCount(1, PvpNotices());
        }

        [TestMethod]
        public async Task StartingToLeaveDropsTheNoticeBeforeTheMapTransferFinishes()
        {
            await EnterArenaAsync();
            _session.Character.IsChangingMapInstance = true;
            World.Clock.AdvanceMilliseconds(3500);
            Assert.IsEmpty(PvpNotices());
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task LeavingDropsTheNoticeEvenAfterReturningToTheSameArena(bool returnToArena)
        {
            await EnterArenaAsync();
            World.Clock.AdvanceSeconds(1);
            var town = World.GetBaseMap(1);
            Assert.IsTrue(MapChangeService.MovePlayer(_session, _arena, town, 0, 0));
            if (returnToArena)
            {
                Assert.IsTrue(MapChangeService.MovePlayer(_session, town, _arena, 0, 0));
            }

            World.Clock.AdvanceSeconds(3);
            Assert.IsEmpty(PvpNotices());
        }

        [TestMethod]
        public async Task AnEntryThatNeverMovesThePlayerSendsNoNotice()
        {
            CharacterGoldIs_(10_000);
            await ThePlayerConfirmsArenaType_(0);
            World.Clock.AdvanceSeconds(4);
            Assert.IsEmpty(PvpNotices());
        }

        [TestMethod]
        public async Task TheFamilyArenaDoesNotSendTheIndividualArenaNotice()
        {
            _arena.Map.Arena = ArenaType.Family;
            await EnterArenaAsync(1);
            World.Clock.AdvanceSeconds(4);
            Assert.IsEmpty(PvpNotices());
        }

        private SayiPacket[] PvpNotices() => _session.LastPackets.OfType<SayiPacket>()
            .Where(p => p.Message == Game18NConstString.PvpAvailable).ToArray();

        private async Task EnterArenaAsync(short type = 0)
        {
            CharacterGoldIs_(10_000);
            _mapChangeService.Setup(m => m.ChangeMapInstanceAsync(_session, _arena.MapInstanceId, It.IsAny<int?>(), It.IsAny<int?>()))
                .Callback<ClientSession, Guid, int?, int?>((session, _, x, y) =>
                    Assert.IsTrue(MapChangeService.MovePlayer(session, World.GetBaseMap(1), _arena, x, y)));
            await ThePlayerConfirmsArenaType_(type);
            Assert.AreSame(_arena, _session.Character.MapInstance);
        }

        private void RunnerShouldBeGoToArena() => Assert.IsTrue(_handler.Handles(NrunRunnerType.GoToArena));

        private void CharacterGoldIs_(long gold) => _session.Character.Gold = gold;

        private void ThePlayerIsInsideAnInstance() =>
            _session.Character.MapInstance.MapInstanceType = MapInstanceType.TimeSpaceInstance;

        private void ThePlayerJustChangedMap() =>
            _session.Character.LastPortal = World.Clock.GetCurrentInstant();

        private Task TheNpcIsAskedForArenaType_(short type) =>
            _handler.HandleAsync(_session, _session.Character.MapInstance.GetNpcById(100), Packet(type));

        private async Task ThePlayerConfirmsArenaType_(short type)
        {
            await TheNpcIsAskedForArenaType_(type);
            await Answer(type);
        }

        private async Task ThePlayerConfirmsArenaTypeWithTheMarketNpc_(short type)
        {
            var packet = Packet(type);
            packet.VisualId = 101;
            await _handler.HandleAsync(_session, _session.Character.MapInstance.GetNpcById(101), packet);
            await Answer(type);
        }

        private Task AnswerWithoutBeingAsked() => Answer(0);

        private Task Answer(short type) => World.Create<ArenaEntryService>().EnterAsync(_session, type);

        private void TheyShouldBeAskedToPay_(long fee)
        {
            var question = _session.LastPackets.OfType<QnaiPacket>().Single();
            Assert.AreEqual(Game18NConstString.GoldRequiredToEnterQuestion, question.Question);
            Assert.AreEqual<object>(fee, question.Game18NArguments.Single());
            PacketAssert.AreEqual(new ArenaPacket { Type = 0, Confirmed = true }, question.YesPacket);
        }

        private Task ArenaTypeZeroIsAskedOfANonNpc() =>
            _handler.HandleAsync(_session, new Mock<IAliveEntity>().Object, Packet(0));

        private static NrunPacket Packet(short type) => new()
        {
            Runner = NrunRunnerType.GoToArena,
            Type = type,
            VisualType = VisualType.Npc,
            VisualId = 100,
        };

        private void CharacterGoldShouldBe_(long expected) => Assert.AreEqual(expected, _session.Character.Gold);

        private void ThePlayerShouldBeSentToTheArena() =>
            _mapChangeService.Verify(x => x.ChangeMapInstanceAsync(_session, _arena.MapInstanceId,
                It.Is<int?>(v => v >= 0 && v <= 3), It.Is<int?>(v => v >= 0 && v <= 1)), Times.Once);

        private void NoMapChangeShouldHaveBeenInvoked() =>
            _mapChangeService.Verify(x => x.ChangeMapInstanceAsync(It.IsAny<ClientSession>(), It.IsAny<System.Guid>(),
                It.IsAny<int?>(), It.IsAny<int?>()), Times.Never);

        private void TheyShouldBeTold_(Game18NConstString message) =>
            Assert.IsTrue(_session.LastPackets.OfType<SayiPacket>().Any(p => p.Message == message));
    }
}
