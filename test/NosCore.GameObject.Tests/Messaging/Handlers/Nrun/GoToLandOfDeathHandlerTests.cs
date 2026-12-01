//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.LandOfDeathService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD.Steps;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Nrun
{
    [TestClass]
    public class GoToLandOfDeathHandlerTests
    {
        private TestWorld World;
        private ClientSession _session;
        private Mock<ILandOfDeathService> _landOfDeath;
        private NpcComponentBundle _npc;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.WalkTo(1, 1);
            _npc = _session.WithNpcAt(100, 1, 1);
            _landOfDeath = World.Freeze<Mock<ILandOfDeathService>>();
            _landOfDeath.Setup(s => s.CanEnterAsync(_session)).ReturnsAsync(true);
        }

        [TestMethod]
        public async Task TalkingToTheNpcAsksWhetherToGoIn()
        {
            await new Spec("Talking to the gatekeeper asks whether to join the Land of Death")
                .WhenAsync(TheNpcIsAskedWithType_, (short)0)
                .Then(ThePlayerIsAskedToJoin)
                .And(TheWindowOpenIs_, NpcDialogWindow.LandOfDeathQuestion)
                .And(ThePlayerIsNotSentIn)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWhoCannotEnterIsNotAsked()
        {
            await new Spec("A player the land refuses is not asked to join")
                .Given(TheLandRefusesThePlayer)
                .WhenAsync(TheNpcIsAskedWithType_, (short)0)
                .Then(NoQuestionIsAsked)
                .And(ThePlayerIsNotSentIn)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConfirmingAfterTheQuestionSendsThePlayerIn()
        {
            await new Spec("Answering yes to the question sends the player into the land")
                .WhenAsync(TheNpcIsAskedWithType_, (short)0)
                .AndAsync(TheNpcIsAskedWithType_, GoToLandOfDeathHandler.ConfirmType)
                .Then(ThePlayerIsSentIn)
                .And(TheWindowOpenIs_, NpcDialogWindow.Conversation)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConfirmingWithoutTheQuestionOnlyAsks()
        {
            await new Spec("A confirmation sent without the question open asks the question instead")
                .WhenAsync(TheNpcIsAskedWithType_, GoToLandOfDeathHandler.ConfirmType)
                .Then(ThePlayerIsAskedToJoin)
                .And(ThePlayerIsNotSentIn)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANonNpcTargetIsIgnored()
        {
            await new Spec("Only an NPC can send the player to the Land of Death")
                .WhenAsync(ANonNpcIsAsked)
                .Then(NoQuestionIsAsked)
                .And(ThePlayerIsNotSentIn)
                .ExecuteAsync();
        }

        private void TheLandRefusesThePlayer() =>
            _landOfDeath.Setup(s => s.CanEnterAsync(_session)).ReturnsAsync(false);

        private static NrunPacket Packet(short type) => new()
        {
            Runner = NrunRunnerType.GoToLandOfDeath,
            Type = type,
            VisualType = VisualType.Npc,
            VisualId = 100,
        };

        private Task TheNpcIsAskedWithType_(short type) =>
            World.Create<GoToLandOfDeathHandler>().HandleAsync(_session, _npc, Packet(type));

        private Task ANonNpcIsAsked() =>
            World.Create<GoToLandOfDeathHandler>().HandleAsync(_session, new Mock<IAliveEntity>().Object, Packet(0));

        private void ThePlayerIsAskedToJoin() =>
            PacketAssert.AreEqual(new QnaiPacket
            {
                YesPacket = Packet(GoToLandOfDeathHandler.ConfirmType),
                Question = Game18NConstString.AskJoinLandOfDeath,
            }, _session.LastPackets.OfType<QnaiPacket>().Last());

        private void NoQuestionIsAsked() => Assert.IsFalse(_session.LastPackets.OfType<QnaiPacket>().Any());

        private void TheWindowOpenIs_(NpcDialogWindow window) =>
            Assert.IsTrue(World.NpcDialogService.IsOpenWith(_session.Character, _npc, window));

        private void ThePlayerIsSentIn() => _landOfDeath.Verify(s => s.EnterAsync(_session), Times.Once);

        private void ThePlayerIsNotSentIn() =>
            _landOfDeath.Verify(s => s.EnterAsync(It.IsAny<ClientSession>()), Times.Never);
    }
}
