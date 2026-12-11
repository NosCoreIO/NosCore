//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.PacketHandlers.Chat;
using NosCore.Packets.ClientPackets.Chat;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.PacketHandlers.Tests.Chat
{
    [TestClass]
    public class ClientBubbleEndPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession _session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
        }

        [TestMethod]
        public async Task ABubbleTheClientEndedIsNoLongerRelayed()
        {
            await new Spec("A bubble the client took down is no longer relayed, even with time left")
                .Given(TheCharacterHasABubbleFor_Minutes, 30)
                .WhenAsync(TheClientEndsTheBubble)
                .Then(NoBubbleShouldBeShown)
                .ExecuteAsync();
        }

        private void TheCharacterHasABubbleFor_Minutes(int minutes)
        {
            _session.Character.SpeechBubble = "Hello there";
            _session.Character.SpeechBubbleExpiresAt = World.Clock.GetCurrentInstant() + Duration.FromMinutes(minutes);
        }

        private Task TheClientEndsTheBubble() =>
            World.Create<ClientBubbleEndPacketHandler>().ExecuteAsync(new ClientBubbleEndPacket(), _session);

        private void NoBubbleShouldBeShown() =>
            Assert.IsNull(_session.Character.GenerateActiveBubble(World.Clock.GetCurrentInstant()));
    }
}
