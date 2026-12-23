//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Guri;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.SheepFarmService;
using NosCore.Packets.ClientPackets.UI;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Guri
{
    [TestClass]
    public class SheepFarmJoinHandlerTests
    {
        private TestWorld World;
        private ClientSession _session;
        private Mock<ISheepFarmService> _sheepFarm;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _sheepFarm = World.Freeze<Mock<ISheepFarmService>>();
        }

        [TestMethod]
        public async Task AnsweringYesSignsUp()
        {
            await new Spec("Answering yes to the Sheep Farm question signs the player up")
                .WhenAsync(ThePlayerAnswersYes)
                .Then(ThePlayerShouldBeSignedUp)
                .ExecuteAsync();
        }

        private Task ThePlayerAnswersYes() => World.Create<SheepFarmJoinHandler>()
            .Handle(new GuriPacketReceivedEvent(_session, new GuriPacket { Type = GuriPacketType.SheepFarmJoin }));

        private void ThePlayerShouldBeSignedUp() => _sheepFarm.Verify(s => s.SignUpAsync(_session), Times.Once);
    }
}
