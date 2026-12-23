//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.EventPackets;
using NosCore.GameObject.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Tests.Networking
{
    // The lines of the Dodge Meteor raid, checked against a packet trace.
    [TestClass]
    public class DodgeMeteorPacketTests
    {
        private readonly ISerializer _serializer = PacketTypes.WorldSerializer();
        private readonly IDeserializer _deserializer = PacketTypes.WorldDeserializer();

        [TestMethod]
        public void TheQuestionIsThePacketLibrarysLineWithTheRaidsOwnTypeAndAnswer()
        {
            var question = new DodgeMeteorQuestionPacket();

            Assert.IsTrue(question.IsValid, string.Join("; ", question.ValidationResult.Select(result => result.ErrorMessage)));
            Assert.AreEqual(_serializer.Serialize(new QnamliPacket
            {
                Type = (QnamlType)6,
                YesPacket = new NosCore.Packets.ClientPackets.UI.GuriPacket { Type = (GuriPacketType)516 },
                Question = Game18NConstString.WantToJoinTheDodgeMeteorRaid,
            }), _serializer.Serialize(question));
        }

        [TestMethod]
        [DataRow("#guri^516")]
        [DataRow("guri 516")]
        public void TheYesToTheQuestionIsTheRaidsOwnPacket(string line) =>
            Assert.IsInstanceOfType<DodgeMeteorJoinPacket>(_deserializer.Deserialize(line));

        [TestMethod]
        [DataRow("#guri^514")]
        [DataRow("#guri^518")]
        public void TheYesToAnotherRaidsQuestionIsNotThisRaids(string line) =>
            Assert.IsNotInstanceOfType<DodgeMeteorJoinPacket>(_deserializer.Deserialize(line));
    }
}
