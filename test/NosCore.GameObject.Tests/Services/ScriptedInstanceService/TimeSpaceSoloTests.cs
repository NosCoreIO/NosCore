//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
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

        private sealed class Script : InstanceScript
        {
            public Script() => Definition = InstanceDefinitionBuilder.Named(TimeSpaceId, "timespace", "timespace")
                .ForTeams(1, 1)
                .Build();
        }

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _friend = await World.CreateSessionAsync();
            _entrance = new GameObject.Services.ScriptedInstanceService.ScriptedInstance { Logic = new Script() };
            _scriptedInstances = World.Freeze<Mock<IScriptedInstanceService>>();
            _scriptedInstances.Setup(s => s.LoadAsync(_entrance)).ReturnsAsync(true);
        }

        [TestMethod]
        public async Task EnteringASoloTimeSpaceInAGroupIsRefused()
        {
            await new Spec("Entering a time-space played alone while in a group says it cannot be done in a group and opens no run")
                .Given(ThePlayerIsInAGroup)
                .WhenAsync(ThePlayerEnters)
                .Then(ThePlayerShouldBeToldNotInAGroup_, true)
                .And(ARunShouldHaveBeenOpened_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EnteringASoloTimeSpaceAloneOpensARun()
        {
            await new Spec("Entering a time-space played alone with no group opens a run")
                .WhenAsync(ThePlayerEnters)
                .Then(ThePlayerShouldBeToldNotInAGroup_, false)
                .And(ARunShouldHaveBeenOpened_Times, 1)
                .ExecuteAsync();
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
    }
}
