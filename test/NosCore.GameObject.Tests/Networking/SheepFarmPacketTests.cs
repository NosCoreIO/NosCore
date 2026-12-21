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
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Networking
{
    // These packets are not in the packet library yet, so their lines are checked here against a packet trace.
    [TestClass]
    public class SheepFarmPacketTests
    {
        private readonly ISerializer _serializer = PacketTypes.WorldSerializer();
        private readonly IDeserializer _deserializer = PacketTypes.WorldDeserializer();

        [TestMethod]
        [DataRow(SrlstPacketType.Open, "srlst 0")]
        [DataRow(SrlstPacketType.Close, "srlst 1")]
        [DataRow(SrlstPacketType.Start, "srlst 3")]
        [DataRow(SrlstPacketType.End, "srlst 4")]
        public void ARankingLineWithoutAPlayerHasOnlyItsType(SrlstPacketType type, string line) =>
            Assert.AreEqual(line, Sent(new SrlstPacket { Type = type }));

        [TestMethod]
        public void AScoreLineNamesThePlayerAndTheirCounts() =>
            Assert.AreEqual("srlst 2 1234 Shepherd -15 1 2", Sent(new SrlstPacket
            {
                Type = SrlstPacketType.Score,
                CharacterId = 1234,
                Name = "Shepherd",
                Score = -15,
                Sheep = 1,
                Kills = 2,
            }));

        [TestMethod]
        public void OpeningAndClosingTheCatchingAreBareHeaders()
        {
            Assert.AreEqual("sh_o", Sent(new ShOpenPacket()));
            Assert.AreEqual("sh_c", Sent(new ShClosePacket()));
        }

        [TestMethod]
        public void TheQuestionIsThePacketLibrarysLineWithTheRaidsOwnTypeAndAnswer() =>
            Assert.AreEqual(_serializer.Serialize(new QnamliPacket
            {
                Type = (QnamlType)4,
                YesPacket = new NosCore.Packets.ClientPackets.UI.GuriPacket { Type = (GuriPacketType)514 },
                Question = Game18NConstString.WantToJoinTheSheepFarmRaid,
            }), Sent(new SheepFarmQuestionPacket()));

        [TestMethod]
        [DataRow("sh 3 10931685", VisualType.Monster, 10931685L)]
        [DataRow("sh 1 1234", VisualType.Player, 1234L)]
        public void ACatchNamesItsTarget(string line, VisualType type, long id) =>
            PacketAssert.AreEqual(new ShPacket { TargetVisualType = type, TargetId = id },
                (ShPacket)_deserializer.Deserialize(line));

        // The line as the world writes it, for a packet the world does not log as invalid when it sends it.
        private string Sent(IPacket packet)
        {
            Assert.IsTrue(packet.IsValid, string.Join("; ", packet.ValidationResult.Select(result => result.ErrorMessage)));
            return _serializer.Serialize(packet);
        }
    }
}
