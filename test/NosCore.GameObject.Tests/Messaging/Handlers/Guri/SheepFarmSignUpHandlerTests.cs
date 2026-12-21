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
    public class SheepFarmSignUpHandlerTests
    {
        private TestWorld World;
        private ClientSession _session;
        private Mock<ISheepFarmService> _sheepFarm;
        private SheepFarmSignUpHandler _handler;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _sheepFarm = World.Freeze<Mock<ISheepFarmService>>();
            _handler = World.Create<SheepFarmSignUpHandler>();
        }

        [TestMethod]
        public async Task AnsweringYesSignsUp()
        {
            await new Spec("Answering yes to the Sheep Farm question signs the player up")
                .WhenAsync(TheClientSends_, (GuriPacketType)514)
                .Then(ThePlayerShouldBeSignedUp_Times, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheInstantCombatAnswerDoesNotSignUp()
        {
            await new Spec("The Instant Combat's answer does not sign the player up for the Sheep Farm")
                .WhenAsync(TheClientSends_, GuriPacketType.EventInWaiting)
                .Then(ThePlayerShouldBeSignedUp_Times, 0)
                .ExecuteAsync();
        }

        private Task TheClientSends_(GuriPacketType type) =>
            _handler.HandleRoutedAsync(new GuriPacketReceivedEvent(_session, new GuriPacket { Type = type }));

        private void ThePlayerShouldBeSignedUp_Times(int times) =>
            _sheepFarm.Verify(s => s.SignUpAsync(_session), Times.Exactly(times));
    }
}
