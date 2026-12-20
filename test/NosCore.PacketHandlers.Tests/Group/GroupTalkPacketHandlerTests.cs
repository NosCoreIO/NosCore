//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core.Services.IdService;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.InterChannelCommunication.Hubs.BlacklistHub;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Networking;
using NosCore.Networking.SessionGroup;
using NosCore.PacketHandlers.Group;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.ClientPackets.Chat;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Group
{
    [TestClass]
    public class GroupTalkPacketHandlerTests
    {
        private TestWorld World;
        private readonly Dictionary<int, ClientSession> _sessions = new();
        private GroupTalkPacketHandler _groupTalkPacketHandler;
        private IGroupInviteService _invites;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            var idServer = new IdService<NosCore.GameObject.Services.GroupService.Group>(1);

            for (var i = 0; i < 3; i++)
            {
                var session = await World.CreateSessionAsync();
                var mockChannel = new Mock<IChannel>();
                mockChannel.Setup(s => s.Id).Returns(Guid.NewGuid().ToString());
                session.RegisterChannel(mockChannel.Object);
                _sessions.Add(i, session);
                var sessionGroupFactoryMock = new Mock<ISessionGroupFactory>();
                sessionGroupFactoryMock.Setup(x => x.Create()).Returns(new Mock<ISessionGroup>().Object);
                session.Character.Group = new NosCore.GameObject.Services.GroupService.Group(GroupType.Group, sessionGroupFactoryMock.Object);
                session.Character.Group.JoinGroup(session.Character);
            }

            _groupTalkPacketHandler = World.Create<GroupTalkPacketHandler>();

            var mock = new Mock<IBlacklistHub>();
            _invites = World.UseReal<IRespawnService, RespawnService>().UseReal<IGroupLootService, GroupLootService>().Create<GroupInviteService>();
        }

        [TestMethod]
        public async Task GroupTalkWhenAloneShouldNotSendMessage()
        {
            await new Spec("Group talk when alone should not send message")
                .WhenAsync(Session0SendsGroupMessage)
                .Then(NoSpkPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GroupTalkWhenInGroupShouldSendMessage()
        {
            await new Spec("Group talk when in group should send message")
                .GivenAsync(TwoSessionsAreGroupedAsync)
                .WhenAsync(Session0SendsGroupMessage)
                .Then(SpkPacketShouldBeSentToGroup)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GroupTalkShouldHaveCorrectSpeakType()
        {
            await new Spec("Group talk should have correct speak type")
                .GivenAsync(TwoSessionsAreGroupedAsync)
                .WhenAsync(Session0SendsGroupMessage)
                .Then(SpkPacketShouldHaveGroupSpeakType)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GroupTalkShouldContainCorrectMessage()
        {
            await new Spec("Group talk should contain correct message")
                .GivenAsync(TwoSessionsAreGroupedAsync)
                .WhenAsync(Session0SendsSpecificMessage)
                .Then(SpkPacketShouldContainCorrectMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGroupLineLongerThanTheChatBoxIsCut()
        {
            await new Spec("A group line longer than the chat box is cut")
                .GivenAsync(TwoSessionsAreGroupedAsync)
                .WhenAsync(Session0SendsALongMessage)
                .Then(SpkPacketShouldHoldTheFirstSixtyCharacters)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABlankGroupLineIsNotSent()
        {
            await new Spec("A blank group line is not sent")
                .GivenAsync(TwoSessionsAreGroupedAsync)
                .WhenAsync(Session0SendsABlankMessage)
                .Then(NoSpkPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GroupTalkInFullGroupShouldWork()
        {
            await new Spec("Group talk in full group should work")
                .GivenAsync(ThreeSessionsAreGroupedAsync)
                .WhenAsync(Session0SendsGroupMessage)
                .Then(SpkPacketShouldBeSentToGroup)
                .ExecuteAsync();
        }

        private async Task TwoSessionsAreGroupedAsync()
        {
            _sessions[1].Character.GroupRequestCharacterIds
                .TryAdd(_sessions[0].Character.CharacterId, World.Clock.GetCurrentInstant());

            await _invites.AcceptAsync(_sessions[0].Character, _sessions[1].Character);
        }

        private async Task ThreeSessionsAreGroupedAsync()
        {
            for (var i = 1; i < 3; i++)
            {
                _sessions[i].Character.GroupRequestCharacterIds
                    .TryAdd(_sessions[0].Character.CharacterId, World.Clock.GetCurrentInstant());

                await _invites.AcceptAsync(_sessions[0].Character, _sessions[i].Character);
            }
        }

        private async Task Session0SendsGroupMessage()
        {
            var packet = new GroupTalkPacket
            {
                Message = "Hello Group!"
            };
            await _groupTalkPacketHandler.ExecuteAsync(packet, _sessions[0]);
        }

        private async Task Session0SendsSpecificMessage()
        {
            var packet = new GroupTalkPacket
            {
                Message = "Test Message 123"
            };
            await _groupTalkPacketHandler.ExecuteAsync(packet, _sessions[0]);
        }

        private async Task Session0SendsABlankMessage()
        {
            await _groupTalkPacketHandler.ExecuteAsync(new GroupTalkPacket { Message = "   " }, _sessions[0]);
        }

        private async Task Session0SendsALongMessage()
        {
            await _groupTalkPacketHandler.ExecuteAsync(new GroupTalkPacket { Message = new string('a', 100) }, _sessions[0]);
        }

        private void SpkPacketShouldHoldTheFirstSixtyCharacters()
        {
            var packet = (SpeakPacket?)_sessions[0].Character.Group.LastPackets.FirstOrDefault(s => s is SpeakPacket);
            Assert.IsNotNull(packet);
            Assert.AreEqual(new string('a', 60), packet.Message);
        }

        private void NoSpkPacketShouldBeSent()
        {
            var packet = _sessions[0].Character.Group.LastPackets.FirstOrDefault(s => s is SpeakPacket);
            Assert.IsNull(packet);
        }

        private void SpkPacketShouldBeSentToGroup()
        {
            var packet = _sessions[0].Character.Group.LastPackets.FirstOrDefault(s => s is SpeakPacket);
            Assert.IsNotNull(packet);
        }

        private void SpkPacketShouldHaveGroupSpeakType()
        {
            var packet = (SpeakPacket?)_sessions[0].Character.Group.LastPackets.FirstOrDefault(s => s is SpeakPacket);
            Assert.IsNotNull(packet);
            Assert.AreEqual(SpeakType.Group, packet.SpeakType);
        }

        private void SpkPacketShouldContainCorrectMessage()
        {
            var packet = (SpeakPacket?)_sessions[0].Character.Group.LastPackets.FirstOrDefault(s => s is SpeakPacket);
            Assert.IsNotNull(packet);
            Assert.AreEqual("Test Message 123", packet.Message);
        }
    }
}
