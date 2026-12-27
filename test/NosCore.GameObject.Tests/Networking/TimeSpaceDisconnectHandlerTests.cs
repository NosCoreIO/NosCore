//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Networking
{
    [TestClass]
    public class TimeSpaceDisconnectHandlerTests
    {
        private TestWorld World;
        private ClientSession _session;
        private Mock<IScriptedInstanceService> _scriptedInstances;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _scriptedInstances = World.Freeze<Mock<IScriptedInstanceService>>();
            _session = await World.CreateSessionAsync();
        }

        private sealed class EmptyScript : InstanceScript;

        [TestMethod]
        public async Task LoggingOutInsideARunOffersItsRoomsForRemoval()
        {
            var room = _session.Character.MapInstance;
            var roomId = room.MapInstanceId;
            var run = World.CreateInstanceRun(
                World.CreateTimeSpaceRunHost(new ScriptedInstance()),
                new EmptyScript(),
                new Dictionary<int, MapInstance> { [1] = room });
            _scriptedInstances.Setup(s => s.GetRun(roomId)).Returns(run);

            await World.Create<TimeSpaceDisconnectHandler>().HandleDisconnectAsync(_session);

            _scriptedInstances.Verify(s => s.DisposeIfEmptyAsync(run, _session), Times.Once);
        }

        [TestMethod]
        public async Task ARunThatGoesOnForgetsTheFallenPlayerWhoLogsOut()
        {
            var room = _session.Character.MapInstance;
            var run = World.CreateInstanceRun(
                World.CreateTimeSpaceRunHost(new ScriptedInstance()),
                new EmptyScript(),
                new Dictionary<int, MapInstance> { [1] = room });
            _scriptedInstances.Setup(s => s.GetRun(room.MapInstanceId)).Returns(run);
            _scriptedInstances.Setup(s => s.DisposeIfEmptyAsync(run, _session)).ReturnsAsync(false);
            await run.PlayerDownAsync(_session.Character);
            Assert.IsTrue(run.IsDown(_session.Character.CharacterId));

            await World.Create<TimeSpaceDisconnectHandler>().HandleDisconnectAsync(_session);
            await run.TickAsync();

            Assert.IsFalse(run.IsDown(_session.Character.CharacterId));
        }

        [TestMethod]
        public async Task LoggingOutOutsideARunRemovesNothing()
        {
            await World.Create<TimeSpaceDisconnectHandler>().HandleDisconnectAsync(_session);

            _scriptedInstances.Verify(s => s.DisposeIfEmptyAsync(It.IsAny<ScriptedInstanceRun>(), It.IsAny<ClientSession?>()), Times.Never);
        }

        [TestMethod]
        public async Task ACharacterWhoseInstanceIsAlreadyGoneRemovesNothing()
        {
            var character = _session.Character;
            character.World.DestroyEntity(character.Entity);

            await World.Create<TimeSpaceDisconnectHandler>().HandleDisconnectAsync(_session);

            _scriptedInstances.Verify(s => s.DisposeIfEmptyAsync(It.IsAny<ScriptedInstanceRun>(), It.IsAny<ClientSession?>()), Times.Never);
        }

        [TestMethod]
        public void TheCharacterIsSavedBeforeItLeavesTheMap()
        {
            ISessionDisconnectHandler map = new MapDisconnectHandler();
            ISessionDisconnectHandler save = World.Create<SaveDisconnectHandler>();

            Assert.IsTrue(save.Order < map.Order);
        }

        [TestMethod]
        public void TheRunIsCheckedOnlyOnceThePlayerHasLeftTheMap()
        {
            ISessionDisconnectHandler map = new MapDisconnectHandler();
            ISessionDisconnectHandler timeSpace = World.Create<TimeSpaceDisconnectHandler>();

            Assert.IsTrue(timeSpace.Order > map.Order);
        }
    }
}
