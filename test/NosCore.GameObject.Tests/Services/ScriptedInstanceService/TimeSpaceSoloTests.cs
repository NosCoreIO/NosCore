//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.ServerPackets.Chats;
using NosCore.GameObject.Ecs.Lifecycles;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ScriptedInstanceService
{
    [TestClass]
    public class TimeSpaceSoloTests
    {
        private const short TimeSpaceId = 668;

        private TestWorld World;
        private ClientSession _session;
        private ClientSession _friend;
        private GameObject.Services.ScriptedInstanceService.ScriptedInstance _entrance;
        private Mock<IScriptedInstanceService> _scriptedInstances;
        private Mock<IMapChangeService> _mapChange;
        private Script _script;
        private MapInstance? _firstRoom;

        private sealed class Script : InstanceScript
        {
            public readonly int Room;

            public Script() => Definition = InstanceDefinitionBuilder.Named(TimeSpaceId, "timespace", "timespace")
                .ForTeams(1, 1)
                .WithRoom(4100, out Room)
                .Build();
        }

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _friend = await World.CreateSessionAsync();
            _script = new Script();
            _entrance = new GameObject.Services.ScriptedInstanceService.ScriptedInstance { Logic = _script };
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            _scriptedInstances = World.Freeze<Mock<IScriptedInstanceService>>();
            _scriptedInstances.Setup(s => s.LoadAsync(_entrance)).ReturnsAsync(true);
            _scriptedInstances.Setup(s => s.InstantiateAsync(_entrance)).ReturnsAsync(CreateRun);
        }

        [TestMethod]
        public async Task EnteringASoloTimeSpaceInAGroupIsRefused()
        {
            await new Spec("Entering a time-space played alone while in a group says it cannot be done in a group and opens no run")
                .Given(ThePlayerIsInAGroup)
                .WhenAsync(ThePlayerEnters)
                .Then(ThePlayerShouldBeToldNotInAGroup_, true)
                .And(ARunShouldHaveBeenOpened_Times, 0)
                .And(ThePlayerShouldBeInTheFirstRoom_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EnteringASoloTimeSpaceAloneOpensARun()
        {
            await new Spec("Entering a time-space played alone with no group opens a run and takes the player to its first room")
                .WhenAsync(ThePlayerEnters)
                .Then(ThePlayerShouldBeToldNotInAGroup_, false)
                .And(ARunShouldHaveBeenOpened_Times, 1)
                .And(ThePlayerShouldBeInTheFirstRoom_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EnteringFromInsideAnotherInstanceIsRefused()
        {
            _session.Character.MapInstance.MapInstanceType = MapInstanceType.TimeSpaceInstance;

            await ThePlayerEnters();

            ARunShouldHaveBeenOpened_Times(0);
            Assert.AreEqual(Game18NConstString.CanNotBeUsedHere, _session.LastPackets.OfType<SayiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task ATradeStartedWhileTheRunIsPreparedKeepsThePlayerOut()
        {
            _scriptedInstances.Setup(s => s.InstantiateAsync(_entrance)).ReturnsAsync(() =>
            {
                PlayerOccupation.TryStartTrade(_session.Character, _friend.Character);
                return CreateRun();
            });

            await ThePlayerEnters();

            ThePlayerShouldBeInTheFirstRoom_(false);
            _scriptedInstances.Verify(s => s.DisposeIfEmptyAsync(It.IsAny<ScriptedInstanceRun>()), Times.Once);
        }

        private void ThePlayerIsInAGroup()
        {
            var party = new Group(GroupType.Group, World.SessionGroupFactory);
            _session.Character.JoinGroup(party);
            _friend.Character.JoinGroup(party);
        }

        private Task ThePlayerEnters() => World.Create<TimeSpaceEntryService>().EnterAsync(_session, _entrance);

        private void ThePlayerShouldBeToldNotInAGroup_(bool told) =>
            Assert.AreEqual(told, _session.LastPackets.OfType<MsgiPacket>()
                .Any(m => m.Message == Game18NConstString.CanNotContinueInGroup && m.Type == MessageType.Default));

        private void ARunShouldHaveBeenOpened_Times(int times) =>
            _scriptedInstances.Verify(s => s.InstantiateAsync(_entrance), Times.Exactly(times));

        private void ThePlayerShouldBeInTheFirstRoom_(bool moved) =>
            _mapChange.Verify(m => m.ChangeMapInstanceAsync(_session, It.Is<Guid>(id => _firstRoom != null && id == _firstRoom.MapInstanceId),
                It.IsAny<int?>(), It.IsAny<int?>()), moved ? Times.Once() : Times.Never());

        private ScriptedInstanceRun CreateRun()
        {
            _firstRoom = World.MapInstanceGeneratorService.CreateMapInstance(
                new GameObject.Map.Map
                {
                    MapId = 4100,
                    NameI18NKey = "room",
                    Data = [4, 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]
                }, Guid.NewGuid(), false, MapInstanceType.TimeSpaceInstance);
            _firstRoom.Sessions = new Mock<ISessionGroup>().Object;
            return World.CreateInstanceRun(
                World.CreateTimeSpaceRunHost(_entrance),
                _script,
                new Dictionary<int, MapInstance> { [_script.Room] = _firstRoom });
        }
    }
}
