//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ScriptedInstanceService
{
    [TestClass]
    public class TimeSpaceRequiredItemTests
    {
        private const short SeedOfPower = 1012;
        private const short OtherItem = 2070;

        private TestWorld World;
        private ClientSession _session;
        private Mock<IScriptedInstanceService> _scriptedInstances;

        private sealed class Script : InstanceScript
        {
            public Script(short vNum, short amount) => Definition =
                InstanceDefinitionBuilder.Named(3, "timespace", "timespace").Requiring(vNum, amount).Build();
        }

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _scriptedInstances = World.Freeze<Mock<IScriptedInstanceService>>();
            _scriptedInstances.Setup(s => s.LoadAsync(It.IsAny<GameObject.Services.ScriptedInstanceService.ScriptedInstance>()))
                .ReturnsAsync(true);
        }

        [TestMethod]
        public async Task MissingSeedsOfPowerAreCountedOut()
        {
            await new Spec("Entering a time-space that needs 9 Seeds of Power without them says how many are needed")
                .WhenAsync(ThePlayerEntersATimeSpaceNeeding__, SeedOfPower, (short)9)
                .Then(ThePlayerShouldBeToldTheyLackSeeds)
                .And(ThePlayerShouldBeToldTheMissionNeeds_Seeds, 9L)
                .And(ThePlayerShouldBeToldTheEnergyFieldFailed)
                .And(NoRunShouldHaveBeenOpened)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherMissingItemIsNamed()
        {
            await new Spec("Entering a time-space that needs another item without it names that item")
                .WhenAsync(ThePlayerEntersATimeSpaceNeeding__, OtherItem, (short)1)
                .Then(ThePlayerShouldBeToldTheItemIsRequired_, OtherItem)
                .And(NoRunShouldHaveBeenOpened)
                .ExecuteAsync();
        }

        private Task ThePlayerEntersATimeSpaceNeeding__(short vNum, short amount) =>
            World.Create<TimeSpaceEntryService>().EnterAsync(_session,
                new GameObject.Services.ScriptedInstanceService.ScriptedInstance { Logic = new Script(vNum, amount) });

        private void ThePlayerShouldBeToldTheyLackSeeds() =>
            Assert.IsTrue(_session.LastPackets.OfType<MsgiPacket>().Any(m => m.Message == Game18NConstString.NotEnoughSeedOfPower));

        private void ThePlayerShouldBeToldTheMissionNeeds_Seeds(long amount)
        {
            var line = _session.LastPackets.OfType<SayiPacket>().Single(s => s.Message == Game18NConstString.SeedsOfPowerNeededForMission);
            Assert.AreEqual<object>(amount, line.Game18NArguments.First());
        }

        private void ThePlayerShouldBeToldTheEnergyFieldFailed() =>
            Assert.IsTrue(_session.LastPackets.OfType<InfoiPacket>().Any(m => m.Message == Game18NConstString.CouldNotExecuteEnergyField));

        private void ThePlayerShouldBeToldTheItemIsRequired_(short vNum) =>
            Assert.AreEqual<object>(vNum.ToString(), _session.LastPackets.OfType<SayiPacket>()
                .Single(s => s.Message == Game18NConstString.FollowingItemRequired).Game18NArguments.First());

        private void NoRunShouldHaveBeenOpened() =>
            _scriptedInstances.Verify(s => s.InstantiateAsync(It.IsAny<GameObject.Services.ScriptedInstanceService.ScriptedInstance>()),
                Times.Never);
    }
}
