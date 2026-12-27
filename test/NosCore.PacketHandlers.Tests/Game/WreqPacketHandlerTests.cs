//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.PacketHandlers.Game;
using NosCore.Packets.ClientPackets.Instance;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using System.Linq;
using NosCore.Tests.Shared;
using SpecLight;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Game
{
    [TestClass]
    public class WreqPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IScriptedInstanceService> Instances;
        private Mock<ITimeSpaceEntryService> Entry;
        private readonly ScriptedInstance Stone = new() { MapId = 1, PositionX = 5, PositionY = 6, Type = ScriptedInstanceType.TimeSpace };

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Instances = World.Freeze<Mock<IScriptedInstanceService>>();
            Entry = World.Freeze<Mock<ITimeSpaceEntryService>>();
        }

        [TestMethod]
        public async Task SteppingOntoAStoneOpensItsCard()
        {
            await new Spec("Stepping onto a stone opens its card")
                .Given(TheCharacterStandsOnAStone)
                .WhenAsync(SendingAWreqWithNoValue)
                .Then(TheCardIsShown)
                .And(TheTimeSpaceIsNotEntered)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AStoneRefusesSomeoneInCombat()
        {
            await new Spec("A character who just attacked is told they cannot enter, and no card opens")
                .Given(TheCharacterStandsOnAStone)
                .And(TheCharacterJustAttacked)
                .WhenAsync(SendingAWreqWithNoValue)
                .Then(TheCharacterIsToldTheyAreInCombat)
                .And(NoCardIsShown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SteppingOntoNothingOpensNoCard()
        {
            await new Spec("Stepping onto nothing opens no card")
                .WhenAsync(SendingAWreqWithNoValue)
                .Then(NoCardIsShown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWreqWithInstanceEntryEntersTheTimeSpace()
        {
            await new Spec("A wreq with instance entry enters the time-space")
                .Given(TheCharacterStandsOnAStone)
                .WhenAsync(SendingAWreqToEnter)
                .Then(TheTimeSpaceIsEntered)
                .And(NoCardIsShown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRecordButtonAsksTheRecordsCost()
        {
            await new Spec("A wreq to enter with the record button asks the record's cost instead of entering")
                .Given(TheCharacterStandsOnAStone)
                .WhenAsync(PressingTheRecordButton)
                .Then(TheRecordsCostIsAsked)
                .And(TheTimeSpaceIsNotEntered)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnsweringAnInviteNeedsNoStone()
        {
            await new Spec("The answer to an invite into a time-space reaches the inviter from anywhere")
                .WhenAsync(AcceptingAnInviteFrom_, 7L)
                .Then(TheInviteFrom_IsAccepted, 7L)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(WreqPacketType.TeamTimeSpaceEntry)]
        [DataRow(WreqPacketType.InstanceEntryLoserMode)]
        public async Task TheOtherButtonsOfTheCardReachTheTimeSpace(WreqPacketType button)
        {
            TheCharacterStandsOnAStone();

            await World.Create<WreqPacketHandler>().ExecuteAsync(new WreqPacket { Value = button, Param = 7 }, Session);

            Entry.Verify(e => e.JoinAsync(Session, Stone, 7), Times.Exactly(button == WreqPacketType.TeamTimeSpaceEntry ? 1 : 0));
            Entry.Verify(e => e.EnterAsync(Session, Stone, true, false), Times.Exactly(button == WreqPacketType.InstanceEntryLoserMode ? 1 : 0));
        }

        private Task AcceptingAnInviteFrom_(long inviterId) =>
            World.Create<WreqPacketHandler>().ExecuteAsync(new WreqPacket { Value = WreqPacketType.TeamTimeSpaceEntry, Param = inviterId }, Session);

        private void TheInviteFrom_IsAccepted(long inviterId) =>
            Entry.Verify(e => e.AnswerInviteAsync(Session, inviterId, true), Times.Once);

        private void TheCharacterJustAttacked() => Session.Character.LastAttack = World.Clock.GetCurrentInstant();

        private void TheCharacterIsToldTheyAreInCombat() =>
            PacketAssert.AreEqual(Session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CantEnterInCombat),
                Session.LastPackets.OfType<SayiPacket>().Single());

        private void TheCharacterStandsOnAStone()
        {
            var (mapId, x, y) = (Session.Character.MapId, Session.Character.PositionX, Session.Character.PositionY);
            Instances.Setup(s => s.GetNear(mapId, x, y)).Returns(Stone);
        }

        private Task SendingAWreqWithNoValue() =>
            World.Create<WreqPacketHandler>().ExecuteAsync(new WreqPacket(), Session);

        private Task SendingAWreqToEnter() =>
            World.Create<WreqPacketHandler>().ExecuteAsync(new WreqPacket { Value = WreqPacketType.InstanceEntry }, Session);

        private Task PressingTheRecordButton() =>
            World.Create<WreqPacketHandler>().ExecuteAsync(new WreqPacket { Value = WreqPacketType.InstanceEntry, Param = 1 }, Session);

        private void TheRecordsCostIsAsked() => Entry.Verify(s => s.AskRecordChallengeAsync(Session, Stone), Times.Once);

        private void TheCardIsShown() => Entry.Verify(s => s.ShowAsync(Session, Stone), Times.Once);

        private void NoCardIsShown() =>
            Entry.Verify(s => s.ShowAsync(It.IsAny<ClientSession>(), It.IsAny<ScriptedInstance>()), Times.Never);

        private void TheTimeSpaceIsEntered() => Entry.Verify(s => s.EnterAsync(Session, Stone, false, false), Times.Once);

        private void TheTimeSpaceIsNotEntered() =>
            Entry.Verify(s => s.EnterAsync(It.IsAny<ClientSession>(), It.IsAny<ScriptedInstance>(), It.IsAny<bool>(), It.IsAny<bool>()), Times.Never);
    }
}
