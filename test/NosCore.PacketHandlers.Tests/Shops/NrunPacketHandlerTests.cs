//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.ProductionService;
using NosCore.GameObject.Services.QuestService;
using NosCore.PacketHandlers.Shops;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD.Steps;
using Microsoft.Extensions.Logging;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Shops
{
    [TestClass]
    public class NrunPacketHandlerTests
    {
        private TestWorld World;
        private static readonly ILogger<NrunPacketHandler> Logger = new Mock<ILogger<NrunPacketHandler>>().Object;
        private NrunPacketHandler _nrunPacketHandler;
        private ClientSession _session;
        private Mock<INrunEventHandler> _fakeHandlerMock;
        private Mock<INrunEventHandler> _npcHandlerMock;
        private readonly Mock<INrunEventHandler> _dataHandlerMock = new();
        private readonly Mock<INrunEventHandler> _windowHandlerMock = new();
        private readonly Mock<IProductionService> _production = new();
        private const short BankDialog = 1;
        private const short MarketDialog = 2;
        private const short ArenaDialog = 3;
        private const short ClosingTalk = 4;
        private RequestNpcPacketHandler _requestNpcPacketHandler;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _fakeHandlerMock = new Mock<INrunEventHandler>();
            _fakeHandlerMock.Setup(h => h.Handles(NrunRunnerType.ChangeClass)).Returns(true);
            _fakeHandlerMock
                .Setup(h => h.HandleAsync(It.IsAny<ClientSession>(), It.IsAny<IAliveEntity?>(), It.IsAny<NrunPacket>()))
                .Returns(Task.CompletedTask);
            _npcHandlerMock = new Mock<INrunEventHandler>();
            _npcHandlerMock.Setup(h => h.Handles(NrunRunnerType.OpenBankFacilities)).Returns(true);
            _npcHandlerMock.SetupGet(h => h.Origin).Returns(NrunOrigin.DialogLine);
            _npcHandlerMock
                .Setup(h => h.HandleAsync(It.IsAny<ClientSession>(), It.IsAny<IAliveEntity?>(), It.IsAny<NrunPacket>()))
                .Returns(Task.CompletedTask);
            _windowHandlerMock.Setup(h => h.Handles(NrunRunnerType.UpgradeItem)).Returns(true);
            _windowHandlerMock.SetupGet(h => h.Origin).Returns(NrunOrigin.NpcWindow);
            _windowHandlerMock
                .Setup(h => h.HandleAsync(It.IsAny<ClientSession>(), It.IsAny<IAliveEntity?>(), It.IsAny<NrunPacket>()))
                .Returns(Task.CompletedTask);
            _nrunPacketHandler = Dispatcher(_fakeHandlerMock.Object, _npcHandlerMock.Object, _windowHandlerMock.Object);
            World.UseReal<INpcRequestService, NpcRequestService>();
            _requestNpcPacketHandler = World.Create<RequestNpcPacketHandler>();
        }

        [TestMethod]
        public async Task NrunWithNullVisualTypeInvokesHandler()
        {
            await new Spec("Nrun with null visual type invokes the matching handler")
                .WhenAsync(ExecutingNrunPacketWithNullType)
                .Then(HandlerShouldBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NrunWithUnknownVisualTypeDoesNotInvokeHandler()
        {
            await new Spec("Nrun with unknown visual type does not invoke the handler")
                .WhenAsync(ExecutingNrunPacketWithUnknownType)
                .Then(HandlerShouldNotBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NrunWithoutRegisteredRunnerDoesNotInvokeHandler()
        {
            await new Spec("Nrun with a runner no handler declares is silently dropped")
                .WhenAsync(ExecutingNrunPacketWithUnregisteredRunner)
                .Then(HandlerShouldNotBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHandlerWrittenForTheRunnerWinsOverOneServingItFromData()
        {
            await new Spec("A handler written for a runner is picked over one serving it from game data")
                .Given(ADataHandlerAlsoServesChangeClass)
                .WhenAsync(ExecutingNrunPacketWithNullType)
                .Then(HandlerShouldBeCalled)
                .And(DataHandlerShouldNotBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NrunWithExistingNpcInvokesHandler()
        {
            await new Spec("Nrun with existing NPC invokes the matching handler")
                .Given(NpcExistsOnMap)
                .WhenAsync(ExecutingNrunPacketWithNpcType)
                .Then(HandlerShouldBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NrunWithExistingPlayerInvokesHandler()
        {
            await new Spec("Nrun with existing player invokes the matching handler")
                .Given(PlayerIsRegistered)
                .WhenAsync(ExecutingNrunPacketWithPlayerType)
                .Then(HandlerShouldBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NpcChoiceAfterTalkingToTheNpcNearbyIsHandled()
        {
            await new Spec("A dialog choice sent to the NPC the character is talking to, next to it, is handled")
                .Given(NpcsStandAt_And_, (short)1, (short)1)
                .AndAsync(TheCharacterTalksToNpc_, 100)
                .WhenAsync(TheCharacterPicksAChoiceOfNpc_, 100L)
                .Then(NpcHandlerShouldBeCalledWithNpc_, 100L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NpcChoiceTheNpcsDialogDoesNotOfferIsIgnored()
        {
            await new Spec("A dialog choice sent to an NPC whose dialog has no such line is ignored")
                .Given(NpcsStandAt_And_, (short)1, (short)1)
                .AndAsync(TheCharacterTalksToNpc_, 102)
                .WhenAsync(TheCharacterPicksAChoiceOfNpc_, 102L)
                .Then(NpcHandlerShouldNotBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWindowTheNpcOpensIsLeftToItsHandler()
        {
            await new Spec("A window the NPC opens outside its dialog lines reaches its handler, which checks what the NPC serves")
                .Given(NpcsStandAt_And_, (short)1, (short)1)
                .AndAsync(TheCharacterTalksToNpc_, 102)
                .WhenAsync(TheCharacterOpensTheUpgradeWindowOfNpc_, 102L)
                .Then(WindowHandlerShouldBeCalledWithNpc_, 102L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheShopLineOfAProductionNpcOpensItsProductionList()
        {
            await new Spec("An NPC whose dialog only has a shop line opens its production list")
                .Given(NpcsStandAt_And_, (short)1, (short)1)
                .And(TheProductionHandlerIsUsed)
                .AndAsync(TheCharacterTalksToNpc_, 102)
                .WhenAsync(TheCharacterOpensTheProductionListOfNpc_, 102L)
                .Then(TheProductionListOfNpc_ShouldOpen, 102L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NpcChoiceWithoutTalkingToTheNpcIsIgnored()
        {
            await new Spec("A dialog choice sent to an NPC whose dialog was never opened is ignored")
                .Given(NpcsStandAt_And_, (short)1, (short)1)
                .WhenAsync(TheCharacterPicksAChoiceOfNpc_, 100L)
                .Then(NpcHandlerShouldNotBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NpcChoiceAfterWalkingAwayIsIgnored()
        {
            await new Spec("A dialog choice sent after walking away from the NPC is ignored")
                .Given(NpcsStandAt_And_, (short)1, (short)1)
                .AndAsync(TheCharacterTalksToNpc_, 100)
                .And(TheCharacterWalksTo_, (short)30, (short)30)
                .WhenAsync(TheCharacterPicksAChoiceOfNpc_, 100L)
                .Then(NpcHandlerShouldNotBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NpcChoiceSentToAnotherNpcIsIgnored()
        {
            await new Spec("A dialog choice sent to another NPC than the one talked to is ignored")
                .Given(NpcsStandAt_And_, (short)1, (short)1)
                .AndAsync(TheCharacterTalksToNpc_, 100)
                .WhenAsync(TheCharacterPicksAChoiceOfNpc_, 101L)
                .Then(NpcHandlerShouldNotBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NpcChoiceFromADialogOpenedOnAnotherMapIsIgnored()
        {
            await new Spec("A dialog choice whose dialog was opened on another map is ignored")
                .Given(NpcsStandAt_And_, (short)1, (short)1)
                .AndAsync(TheCharacterTalksToNpc_, 100)
                .And(TheDialogWasLeftOnAnotherMap)
                .WhenAsync(TheCharacterPicksAChoiceOfNpc_, 100L)
                .Then(NpcHandlerShouldNotBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NpcChoiceSentToAPlayerIsIgnored()
        {
            await new Spec("A dialog choice naming the player is ignored when no NPC was talked to")
                .Given(PlayerIsRegistered)
                .WhenAsync(TheCharacterPicksAChoiceNamingAPlayer)
                .Then(NpcHandlerShouldNotBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AQuestTalkButtonNamingThePlayerGoesToTheNpcTalkedTo()
        {
            await new Spec("A quest's closing talk names the player, and its button is served by the NPC the player talked to")
                .Given(NpcsStandAt_And_, (short)1, (short)1)
                .AndAsync(TheCharacterTalksToNpc_, 100)
                .WhenAsync(TheCharacterPicksAChoiceNamingAPlayer)
                .Then(NpcHandlerShouldBeCalledWithNpc_, 100L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AQuestTalkButtonTheNpcTalkedToDoesNotOfferIsIgnored()
        {
            await new Spec("A button naming the player that the NPC talked to does not offer is ignored")
                .Given(NpcsStandAt_And_, (short)1, (short)1)
                .AndAsync(TheCharacterTalksToNpc_, 102)
                .WhenAsync(TheCharacterPicksAChoiceNamingAPlayer)
                .Then(NpcHandlerShouldNotBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TalkingFromTooFarDoesNotOpenTheDialog()
        {
            await new Spec("Talking to an NPC out of reach opens no dialog, so its choices are ignored")
                .Given(NpcsStandAt_And_, (short)20, (short)20)
                .AndAsync(TheCharacterTalksToNpc_, 100)
                .WhenAsync(TheCharacterPicksAChoiceOfNpc_, 100L)
                .Then(NpcHandlerShouldNotBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(NrunRunnerType.Teleport, 1, true)]
        [DataRow(NrunRunnerType.Teleport, 2, false)]
        [DataRow(NrunRunnerType.GoToArena, 1, false)]
        public async Task OnlyALineOfTheNpcsOwnDialogIsServed(NrunRunnerType runner, int argument, bool served)
        {
            GivenAnyLineIsServed();
            NpcsStandAt_And_(1, 1);
            await TheCharacterTalksToNpc_(100);

            await PickAsync(runner, (short)argument, VisualType.Npc, 100);

            LinesServedShouldBe(served ? 1 : 0);
        }

        [TestMethod]
        [DataRow(ClosingTalk, true)]
        [DataRow(MarketDialog, false)]
        public async Task ALineOfAQuestsClosingTalkIsServedOnceItIsHandedIn(int closingTalk, bool served)
        {
            GivenAnyLineIsServed();
            NpcsStandAt_And_(1, 1);
            _session.Character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
            {
                QuestId = 1,
                CompletedOn = NodaTime.Instant.FromUnixTimeSeconds(1),
                Quest = new NosCore.GameObject.Services.QuestService.Quest { QuestId = 1, EndDialogId = closingTalk, QuestObjectives = [] },
            });
            await TheCharacterTalksToNpc_(102);

            await PickAsync(NrunRunnerType.GoToForgottenArchipelago, 0, VisualType.Player, _session.Character.VisualId);

            LinesServedShouldBe(served ? 1 : 0);
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task YesToTheLandOfDeathQuestionIsServedOnlyWhileItIsAsked(bool asked)
        {
            GivenAnyLineIsServed();
            NpcsStandAt_And_(1, 1);
            await TheCharacterTalksToNpc_(100);
            if (asked)
            {
                World.NpcDialogService.Open(_session.Character, _session.Character.MapInstance.GetNpcById(100).NotNull(),
                    NpcDialogWindow.LandOfDeathQuestion);
            }

            await PickAsync(NrunRunnerType.GoToLandOfDeath, GoToLandOfDeathHandler.ConfirmType, VisualType.Npc, 100);

            LinesServedShouldBe(asked ? 1 : 0);
        }

        private void GivenAnyLineIsServed()
        {
            _dataHandlerMock.Setup(h => h.Handles(It.IsAny<NrunRunnerType>())).Returns(true);
            _dataHandlerMock.SetupGet(h => h.Origin).Returns(NrunOrigin.DialogLine);
            _nrunPacketHandler = Dispatcher(_dataHandlerMock.Object);
        }

        private Task PickAsync(NrunRunnerType runner, short argument, VisualType visualType, long visualId) => _nrunPacketHandler.ExecuteAsync(
            new NrunPacket { Runner = runner, Type = argument, VisualType = visualType, VisualId = visualId }, _session);

        private void LinesServedShouldBe(int times) =>
            _dataHandlerMock.Verify(h => h.HandleAsync(
                It.IsAny<ClientSession>(), It.IsAny<IAliveEntity?>(), It.IsAny<NrunPacket>()), Times.Exactly(times));

        private NrunPacketHandler Dispatcher(params INrunEventHandler[] handlers) => new(Logger, World.LogLanguageLocalizer,
            World.SessionRegistry, World.NpcDialogService,
            new NpcTalkButtonCatalog(new List<NpcTalkButtonDto>
            {
                new() { NpcTalkButtonId = Guid.NewGuid(), DialogId = BankDialog, Runner = NrunRunnerType.OpenBankFacilities, Argument = 0 },
                new() { NpcTalkButtonId = Guid.NewGuid(), DialogId = BankDialog, Runner = NrunRunnerType.Teleport, Argument = 1 },
                new() { NpcTalkButtonId = Guid.NewGuid(), DialogId = BankDialog, Runner = NrunRunnerType.GoToLandOfDeath, Argument = 0 },
                new() { NpcTalkButtonId = Guid.NewGuid(), DialogId = BankDialog, NextDialogId = ArenaDialog },
                new() { NpcTalkButtonId = Guid.NewGuid(), DialogId = ArenaDialog, Runner = NrunRunnerType.GoToArena, Argument = 1 },
                new() { NpcTalkButtonId = Guid.NewGuid(), DialogId = ClosingTalk, Runner = NrunRunnerType.GoToForgottenArchipelago, Argument = 0 },
            }),
            handlers);

        private void NpcsStandAt_And_(short x, short y) =>
            _session.WithNpcs(
                new NosCore.Data.Dto.MapNpcDto { MapNpcId = 100, MapX = x, MapY = y, Dialog = BankDialog },
                new NosCore.Data.Dto.MapNpcDto { MapNpcId = 101, MapX = x, MapY = y, Dialog = BankDialog },
                new NosCore.Data.Dto.MapNpcDto { MapNpcId = 102, MapX = x, MapY = y, Dialog = MarketDialog });

        private void TheProductionHandlerIsUsed() =>
            _nrunPacketHandler = Dispatcher(new OpenProductionHandler(_production.Object));

        private Task TheCharacterOpensTheProductionListOfNpc_(long npcId) => _nrunPacketHandler.ExecuteAsync(
            new NrunPacket { Runner = NrunRunnerType.OpenProduction, VisualType = VisualType.Npc, VisualId = npcId, Type = 12 }, _session);

        private void TheProductionListOfNpc_ShouldOpen(long npcId) =>
            _production.Verify(p => p.OpenAsync(_session, It.Is<NpcComponentBundle>(n => n.VisualId == npcId)), Times.Once);

        private Task TheCharacterOpensTheUpgradeWindowOfNpc_(long npcId) => _nrunPacketHandler.ExecuteAsync(
            new NrunPacket { Runner = NrunRunnerType.UpgradeItem, VisualType = VisualType.Npc, VisualId = npcId, Type = 0 }, _session);

        private void WindowHandlerShouldBeCalledWithNpc_(long npcId) =>
            _windowHandlerMock.Verify(h => h.HandleAsync(_session,
                It.Is<IAliveEntity?>(t => t != null && t.VisualType == VisualType.Npc && t.VisualId == npcId),
                It.IsAny<NrunPacket>()), Times.Once);

        private Task TheCharacterTalksToNpc_(int npcId) => _requestNpcPacketHandler.ExecuteAsync(
            new RequestNpcPacket { Type = VisualType.Npc, TargetId = npcId }, _session);

        private void TheCharacterWalksTo_(short x, short y) => _session.WalkTo(x, y);

        private void TheDialogWasLeftOnAnotherMap() => _session.WithDialogLeftOnAnotherMap();

        private Task TheCharacterPicksAChoiceOfNpc_(long npcId) => _nrunPacketHandler.ExecuteAsync(
            new NrunPacket { Runner = NrunRunnerType.OpenBankFacilities, VisualType = VisualType.Npc, VisualId = npcId, Type = 0 }, _session);

        private Task TheCharacterPicksAChoiceNamingAPlayer() => _nrunPacketHandler.ExecuteAsync(
            new NrunPacket { Runner = NrunRunnerType.OpenBankFacilities, VisualType = VisualType.Player, VisualId = _session.Character.VisualId, Type = 0 }, _session);

        private void NpcHandlerShouldBeCalledWithNpc_(long npcId) =>
            _npcHandlerMock.Verify(h => h.HandleAsync(_session,
                It.Is<IAliveEntity?>(t => t != null && t.VisualType == VisualType.Npc && t.VisualId == npcId),
                It.IsAny<NrunPacket>()), Times.Once);

        private void NpcHandlerShouldNotBeCalled() =>
            _npcHandlerMock.Verify(h => h.HandleAsync(
                It.IsAny<ClientSession>(), It.IsAny<IAliveEntity?>(), It.IsAny<NrunPacket>()), Times.Never);

        private void NpcExistsOnMap()
        {
            var npc = new NosCore.Data.Dto.MapNpcDto
            {
                MapNpcId = 100,
                MapId = _session.Character.MapInstance.Map.MapId,
                MapX = 1,
                MapY = 1,
                VNum = 1
            };
            _session.Character.MapInstance.LoadNpcs(
                new List<NosCore.Data.Dto.MapNpcDto> { npc },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NosCore.Data.StaticEntities.NpcMonsterDto> { new() { NpcMonsterVNum = 1 } }));
        }

        private void PlayerIsRegistered()
        {
            World.SessionRegistry.Register(new SessionInfo
            {
                ChannelId = _session.Channel.NotNull().Id,
                SessionId = _session.SessionId,
                Sender = _session,
                AccountName = _session.Account.Name,
                Disconnect = () => Task.CompletedTask,
                CharacterId = _session.Character.CharacterId,
                MapInstanceId = _session.Character.MapInstance.MapInstanceId
            });
        }

        private Task ExecutingNrunPacketWithNpcType() => _nrunPacketHandler.ExecuteAsync(
            new NrunPacket { Runner = NrunRunnerType.ChangeClass, VisualType = VisualType.Npc, VisualId = 100, Type = 0 }, _session);

        private Task ExecutingNrunPacketWithPlayerType() => _nrunPacketHandler.ExecuteAsync(
            new NrunPacket { Runner = NrunRunnerType.ChangeClass, VisualType = VisualType.Player, VisualId = _session.Character.VisualId, Type = 0 }, _session);

        private Task ExecutingNrunPacketWithNullType() => _nrunPacketHandler.ExecuteAsync(
            new NrunPacket { Runner = NrunRunnerType.ChangeClass, VisualType = null, VisualId = 0, Type = 0 }, _session);

        private Task ExecutingNrunPacketWithUnknownType() => _nrunPacketHandler.ExecuteAsync(
            new NrunPacket { Runner = NrunRunnerType.ChangeClass, VisualType = VisualType.Object, VisualId = 1, Type = 0 }, _session);

        private Task ExecutingNrunPacketWithUnregisteredRunner() => _nrunPacketHandler.ExecuteAsync(
            new NrunPacket { Runner = NrunRunnerType.OpenProduction, VisualType = null, VisualId = 0, Type = 0 }, _session);

        private void ADataHandlerAlsoServesChangeClass()
        {
            _dataHandlerMock.Setup(h => h.Handles(NrunRunnerType.ChangeClass)).Returns(true);
            _dataHandlerMock.SetupGet(h => h.ServesFromData).Returns(true);
            _nrunPacketHandler = Dispatcher(_dataHandlerMock.Object, _fakeHandlerMock.Object);
        }

        [TestMethod]
        [DataRow(0, true)]
        [DataRow(5, false)]
        public async Task AHandlerOfOneOptionLeavesTheOthersToTheData(int option, bool answered)
        {
            ADataHandlerAlsoServesChangeClass();
            _fakeHandlerMock.SetupGet(h => h.Option).Returns((short)option);

            await ExecutingNrunPacketWithNullType();

            _fakeHandlerMock.Verify(h => h.HandleAsync(
                It.IsAny<ClientSession>(), It.IsAny<IAliveEntity?>(), It.IsAny<NrunPacket>()), Times.Exactly(answered ? 1 : 0));
            _dataHandlerMock.Verify(h => h.HandleAsync(
                It.IsAny<ClientSession>(), It.IsAny<IAliveEntity?>(), It.IsAny<NrunPacket>()), Times.Exactly(answered ? 0 : 1));
        }

        private void DataHandlerShouldNotBeCalled() =>
            _dataHandlerMock.Verify(h => h.HandleAsync(
                It.IsAny<ClientSession>(), It.IsAny<IAliveEntity?>(), It.IsAny<NrunPacket>()), Times.Never);

        private void HandlerShouldBeCalled()
        {
            _fakeHandlerMock.Verify(h => h.HandleAsync(
                It.IsAny<ClientSession>(), It.IsAny<IAliveEntity?>(), It.IsAny<NrunPacket>()), Times.Once);
        }

        private void HandlerShouldNotBeCalled()
        {
            _fakeHandlerMock.Verify(h => h.HandleAsync(
                It.IsAny<ClientSession>(), It.IsAny<IAliveEntity?>(), It.IsAny<NrunPacket>()), Times.Never);
        }
    }
}
