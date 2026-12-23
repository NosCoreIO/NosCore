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
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Networking
{
    // The lines of the Bushi King Defence raid, checked against a packet trace. The ids are made up.
    [TestClass]
    public class BushiKingDefencePacketTests
    {
        private readonly ISerializer _serializer = PacketTypes.WorldSerializer();
        private readonly IDeserializer _deserializer = PacketTypes.WorldDeserializer();

        [TestMethod]
        public void TheQuestionIsThePacketLibrarysLineWithTheRaidsOwnTypeAndAnswer() =>
            Assert.AreEqual(_serializer.Serialize(new QnamliPacket
            {
                Type = (QnamlType)9,
                YesPacket = new NosCore.Packets.ClientPackets.UI.GuriPacket { Type = (GuriPacketType)518 },
                Question = Game18NConstString.WantToJoinTheBushiKingDefenceRaid,
            }), Sent(new BushiKingQuestionPacket()));

        [TestMethod]
        public void TheButtonsOpenWithTheirNumberAndShutWithABareHeader()
        {
            Assert.AreEqual("toria_o 1266", Sent(new ToriaOpenPacket()));
            Assert.AreEqual("toris_o 1267", Sent(new TorisOpenPacket()));
            Assert.AreEqual("toria_c", Sent(new ToriaClosePacket()));
            Assert.AreEqual("toris_c", Sent(new TorisClosePacket()));
        }

        [TestMethod]
        public void AKingsBarNamesTheKingItsHpAndItsFullHp()
        {
            Assert.AreEqual("tbboss 3 2041 152034 193262", Sent(new TbbossPacket { VisualId = 2041, Hp = 152034, MaxHp = 193262 }));
            Assert.AreEqual("trboss 3 2042 193262 193262", Sent(new TrbossPacket { VisualId = 2042, Hp = 193262, MaxHp = 193262 }));
        }

        // The packet library's own line for a monster, but for the side: its faction has no name for 1 or 2.
        [TestMethod]
        [DataRow((short)839, 66, 36, 3, 2)]
        [DataRow((short)839, 6, 36, 1, 1)]
        [DataRow((short)2201, 10, 35, 2, 1)]
        [DataRow((short)2200, 62, 37, 2, 2)]
        public void AMonsterOfTheRaidComesIntoViewAsAnyMonsterDoesMarkedWithItsSide(short vNum, int x, int y, int facing, int side) =>
            Assert.AreEqual(_serializer.Serialize(new InPacket
            {
                VisualType = VisualType.Monster,
                VNum = vNum.ToString(),
                VisualId = 2041,
                PositionX = (short)x,
                PositionY = (short)y,
                Direction = (byte)facing,
                InNonPlayerSubPacket = new InNonPlayerSubPacket
                {
                    InAliveSubPacket = new InAliveSubPacket { Hp = 100, Mp = 100 },
                    Faction = (InFactionType)side,
                    SpawnEffect = SpawnEffectType.Summon,
                },
            }), Sent(new SidedMonsterInPacket
            {
                VNum = vNum,
                VisualId = 2041,
                PositionX = (short)x,
                PositionY = (short)y,
                Direction = (byte)facing,
                Side = (byte)side,
            }));

        [TestMethod]
        [DataRow("toria 3 2043", VisualType.Monster, 2043L)]
        [DataRow("toria 1 1234", VisualType.Player, 1234L)]
        public void TheAttackButtonNamesItsTarget(string line, VisualType type, long id) =>
            PacketAssert.AreEqual(new ToriaPacket { TargetVisualType = type, TargetId = id },
                (ToriaPacket)_deserializer.Deserialize(line));

        [TestMethod]
        public void TheSkillButtonNamesItsTarget() =>
            PacketAssert.AreEqual(new TorisPacket { TargetVisualType = 1, TargetId = 1234 },
                (TorisPacket)_deserializer.Deserialize("toris 1 1234"));

        [TestMethod]
        public void TheSkillButtonWithNothingSelectedNamesNoTarget()
        {
            var packet = (TorisPacket)_deserializer.Deserialize("toris 1520");

            Assert.IsTrue(packet.IsValid);
            Assert.AreEqual(1520, packet.TargetVisualType);
            Assert.IsNull(packet.TargetId);
        }

        // The line as the world writes it, for a packet the world does not log as invalid when it sends it.
        private string Sent(IPacket packet)
        {
            Assert.IsTrue(packet.IsValid, string.Join("; ", packet.ValidationResult.Select(result => result.ErrorMessage)));
            return _serializer.Serialize(packet);
        }
    }
}
