//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.ChannelCommunicationService.Handlers;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Tests.Shared;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ChannelCommunicationService.Handlers
{
    [TestClass]
    public class FamilyMemberUpdateHandlerTests
    {
        private TestWorld World;
        private ClientSession _member;
        private ClientSession _subject;
        private ClientSession _outsider;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _member = await World.CreateSessionAsync();
            _subject = await World.CreateSessionAsync();
            _outsider = await World.CreateSessionAsync();
            _member.Character.Family = new NosCore.GameObject.Services.FamilyService.Family { FamilyId = 42, Name = "Testers" };
            _subject.Character.Family = _member.Character.Family;
            _outsider.Character.Family = null;
            var sessions = new[] { _member, _subject, _outsider };
            World.Freeze<Mock<ISessionRegistry>>().Setup(s => s.GetSessions(It.IsAny<Func<ClientSession, bool>?>()))
                .Returns((Func<ClientSession, bool>? predicate) => predicate == null ? sessions : sessions.Where(predicate));
            foreach (var session in sessions)
            {
                session.LastPackets.Clear();
            }
        }

        [TestMethod]
        public async Task AMemberLoggingInIsMarkedOnlineInTheOtherMembersLists()
        {
            await World.Create<FamilyMemberConnectionDataMessageChannelCommunicationMessageHandler>().Handle(new FamilyMemberConnectionData
            {
                FamilyId = 42,
                CharacterId = _subject.Character.CharacterId,
                IsConnected = true
            });

            PacketAssert.AreEqual(new GconPacket
            {
                Members = [new GconSubPacket { CharacterId = _subject.Character.CharacterId, IsConnected = true }]
            }, _member.LastPackets.OfType<GconPacket>().Single());
            Assert.IsFalse(_subject.LastPackets.OfType<GconPacket>().Any());
            Assert.IsFalse(_outsider.LastPackets.OfType<GconPacket>().Any());
        }

        [TestMethod]
        public async Task AMemberLevellingUpIsShownWithTheNewLevelsInEveryMembersList()
        {
            await World.Create<FamilyMemberLevelDataMessageChannelCommunicationMessageHandler>().Handle(new FamilyMemberLevelData
            {
                FamilyId = 42,
                CharacterId = _subject.Character.CharacterId,
                Level = 85,
                HeroLevel = 12
            });

            foreach (var session in new[] { _member, _subject })
            {
                PacketAssert.AreEqual(new GlvPacket
                {
                    Members = [new GlvSubPacket { CharacterId = _subject.Character.CharacterId, Level = 85, HeroLevel = 12 }]
                }, session.LastPackets.OfType<GlvPacket>().Single());
            }

            Assert.IsFalse(_outsider.LastPackets.OfType<GlvPacket>().Any());
        }
    }
}
