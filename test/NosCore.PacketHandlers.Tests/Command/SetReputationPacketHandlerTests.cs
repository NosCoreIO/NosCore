//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations;
using NosCore.PacketHandlers.Command;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using SpecLight;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Command
{
    [TestClass]
    public class SetReputationPacketHandlerTests : SelfOrRemoteStatHandlerTests<SetReputationPacketHandler, SetReputationPacket>
    {
        protected override UpdateStatActionType Action => UpdateStatActionType.UpdateReputation;

        protected override long Value => 100000;

        protected override SetReputationPacket Packet(string name) => new() { Name = name, Reputation = 100000 };

        protected override void ShouldHaveChangedTheCaller() => Assert.AreEqual(100000L, Session.Character.Reputation);

        [TestMethod]
        public async Task RaisingOwnReputationShouldAnnounceTheGain()
        {
            await new Spec("Raising own reputation should announce the gain")
                .Given(CharacterHasReputation_, 40000L)
                .WhenAsync(SendingWithTheCallersName)
                .Then(ShouldReceiveReputationMessage_And_, Game18NConstString.ReputationIncreased, 60000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LoweringOwnReputationShouldAnnounceTheLoss()
        {
            await new Spec("Lowering own reputation should announce the loss")
                .Given(CharacterHasReputation_, 150000L)
                .WhenAsync(SendingWithTheCallersName)
                .Then(ShouldReceiveReputationMessage_And_, Game18NConstString.ReputationReduced, 50000L)
                .ExecuteAsync();
        }

        private void CharacterHasReputation_(long reputation) => Session.Character.Reputation = reputation;

        private void ShouldReceiveReputationMessage_And_(Game18NConstString message, long amount)
        {
            var packet = Session.LastPackets.OfType<SayiPacket>().Single(p => p.Message == message);
            Assert.AreEqual(amount, packet.Game18NArguments[0]);
            Assert.AreEqual(100000L, Session.Character.Reputation);
        }
    }
}
