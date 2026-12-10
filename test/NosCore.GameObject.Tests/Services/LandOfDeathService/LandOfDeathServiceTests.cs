//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.ServerPackets.Event;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using LandOfDeath = NosCore.GameObject.Services.LandOfDeathService.LandOfDeathService;

namespace NosCore.GameObject.Tests.Services.LandOfDeathService
{
    [TestClass]
    public class LandOfDeathServiceTests
    {
        private sealed class LevelledLand : InstanceScript
        {
            public LevelledLand() => Definition = InstanceDefinitionBuilder.Named(0, LandOfDeath.Script, LandOfDeath.Script)
                .ForLevels(55, 99)
                .Build();
        }

        private TestWorld World;
        private LandOfDeath _service;
        private ClientSession _session;
        private bool _canEnter;
        private Mock<IScriptedInstanceService> _instances;
        private Mock<IMapChangeService> _mapChange;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _instances = World.Freeze<Mock<IScriptedInstanceService>>();
            _instances.Setup(s => s.LoadScriptAsync(LandOfDeath.Script)).ReturnsAsync(new LevelledLand());
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            _service = World.Create<LandOfDeath>();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(0);
            _session.Character.Level = 60;
        }

        [TestMethod]
        public async Task OnlyFamilyMembersMayEnter()
        {
            await new Spec("A player without a family is told only family members can enter")
                .Given(TheLandOfDeathIsOpen)
                .WhenAsync(CheckingTheEntrance)
                .Then(TheyShouldBeTurnedAwayWith_, Game18NConstString.NeedFamilyForLandOfDeath)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NobodyEntersWhileTheGateIsClosed()
        {
            await new Spec("A family member cannot enter while the Land of Death is closed")
                .Given(TheCharacterIsInAFamily)
                .WhenAsync(CheckingTheEntrance)
                .Then(TheyShouldBeTurnedAwayWith_, Game18NConstString.NotAuthorised)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PlayersUnderLevelFiftyFiveCannotEnter()
        {
            await new Spec("A family member under level 55 is told the level they need")
                .Given(TheCharacterIsInAFamily)
                .And(TheCharacterIsLevel_, (byte)54)
                .And(TheLandOfDeathIsOpen)
                .WhenAsync(CheckingTheEntrance)
                .Then(TheyShouldBeTurnedAwayWith_, Game18NConstString.TooLowLevelToEntry)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFamilyMemberOfLevelFiftyFiveEnters()
        {
            await new Spec("A level 55 family member may enter while the gate is open")
                .Given(TheCharacterIsInAFamily)
                .And(TheCharacterIsLevel_, (byte)55)
                .And(TheLandOfDeathIsOpen)
                .WhenAsync(CheckingTheEntrance)
                .Then(TheyShouldBeAllowedIn)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheGateOpensOnlyOnceAtATime()
        {
            await new Spec("Opening a gate that is already open does nothing")
                .Given(TheLandOfDeathIsOpen)
                .Then(OpeningItAgainShouldFail)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADeadPlayerCannotEnter()
        {
            await new Spec("A dead family member cannot enter")
                .Given(TheCharacterIsInAFamily)
                .And(TheLandOfDeathIsOpen)
                .And(TheCharacterIsDead)
                .WhenAsync(CheckingTheEntrance)
                .Then(TheyShouldBeTurnedAwaySilently)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NobodyIsMovedWhenTheLandCannotBeMade()
        {
            await new Spec("A land that fails to start moves nobody")
                .Given(TheCharacterIsInAFamily)
                .And(TheLandOfDeathIsOpen)
                .WhenAsync(EnteringAsync)
                .Then(NobodyShouldBeMoved)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallenPlayerIsAskedToReviveInPlace()
        {
            await new Spec("A fallen player is asked whether to use a Saver to revive in place")
                .WhenAsync(AskingToReviveAsync)
                .Then(TheyShouldBeAskedToReviveInPlace)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GoingBackToTheEntranceRevivesWithOneHitPoint()
        {
            await new Spec("Returning to the entrance revives the player and moves them to their map")
                .Given(TheCharacterIsDead)
                .WhenAsync(ReturningToTheEntranceAsync)
                .Then(TheyShouldBeAliveWith_HitPoints, 1)
                .And(TheyShouldBeMovedToTheirMap)
                .And(TheyShouldBeTold_, Game18NConstString.ReturnToEntranceLandOfDeath)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeavingClearsTheEventDisplay()
        {
            await new Spec("Leaving the land clears the time-space display")
                .WhenAsync(LeavingAsync)
                .Then(TheEventDisplayShouldBeCleared)
                .ExecuteAsync();
        }

        private void OpeningItAgainShouldFail() => Assert.IsFalse(_service.TryStart());

        private void TheCharacterIsDead()
        {
            _session.Character.Hp = 0;
            _session.Character.IsAlive = false;
        }

        private async Task EnteringAsync() => await _service.EnterAsync(_session);

        private Task AskingToReviveAsync() => _service.AskReviveAsync(_session.Character);

        private Task ReturningToTheEntranceAsync() => _service.ReturnToEntranceAsync(_session);

        private Task LeavingAsync() => _service.LeaveAsync(_session);

        private void TheyShouldBeTurnedAwaySilently()
        {
            Assert.IsFalse(_canEnter);
            Assert.IsFalse(_session.LastPackets.OfType<MsgiPacket>().Any());
        }

        private void NobodyShouldBeMoved() =>
            _mapChange.Verify(s => s.ChangeMapInstanceAsync(It.IsAny<ClientSession>(), It.IsAny<Guid>(), It.IsAny<int?>(), It.IsAny<int?>()), Times.Never);

        private void TheyShouldBeAskedToReviveInPlace()
        {
            var question = _session.LastPackets.OfType<DlgiPacket>().Single();
            Assert.AreEqual(Game18NConstString.AskWantToUse, question.Question);
            Assert.AreEqual(RevivalType.InPlace, ((RevivalPacket?)question.YesPacket).NotNull().Type);
            Assert.AreEqual(RevivalType.AtSavePoint, ((RevivalPacket?)question.NoPacket).NotNull().Type);
        }

        private void TheyShouldBeAliveWith_HitPoints(int hp)
        {
            Assert.IsTrue(_session.Character.IsAlive);
            Assert.AreEqual(hp, _session.Character.Hp);
        }

        private void TheyShouldBeMovedToTheirMap()
        {
            var character = _session.Character;
            _mapChange.Verify(s => s.ChangeMapAsync(_session, character.MapId, character.MapX, character.MapY), Times.Once);
        }

        private void TheyShouldBeTold_(Game18NConstString message) =>
            Assert.IsTrue(_session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == message));

        private void TheEventDisplayShouldBeCleared() =>
            Assert.AreEqual(EventPacketType.ClearTimeSpaceUI, _session.LastPackets.OfType<EventPacket>().Single().Type);

        private void TheCharacterIsInAFamily() => _session.Character.Family = new Family { FamilyId = 1, Name = "Testers" };

        private void TheCharacterIsLevel_(byte level) => _session.Character.Level = level;

        private void TheLandOfDeathIsOpen()
        {
            Assert.IsTrue(_service.TryStart());
            Assert.IsTrue(SpinWait.SpinUntil(() => _service.IsGateOpen, TimeSpan.FromSeconds(5)));
        }

        private async Task CheckingTheEntrance() => _canEnter = await _service.CanEnterAsync(_session);

        private void TheyShouldBeTurnedAwayWith_(Game18NConstString message)
        {
            Assert.IsFalse(_canEnter);
            Assert.IsTrue(_session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == message));
        }

        private void TheyShouldBeAllowedIn()
        {
            Assert.IsTrue(_canEnter);
            Assert.IsFalse(_session.LastPackets.OfType<MsgiPacket>().Any());
        }
    }
}
