//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core.Services.IdService;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.InterChannelCommunication.Hubs.BlacklistHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.Networking;
using NosCore.Networking.SessionGroup;
using NosCore.PacketHandlers.Group;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Group
{
    [TestClass]
    public class PJoinEdgeCaseTests
    {
        private TestWorld World;
        private readonly List<ClientSession> _sessions = new();
        private PjoinPacketHandler _handler;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            for (var i = 0; i < 4; i++)
            {
                var session = await World.CreateSessionAsync();
                var channel = new Mock<IChannel>();
                channel.Setup(s => s.Id).Returns(Guid.NewGuid().ToString());
                session.RegisterChannel(channel.Object);
                var groups = new Mock<ISessionGroupFactory>();
                groups.Setup(x => x.Create()).Returns(new Mock<ISessionGroup>().Object);
                session.Character.Group = new NosCore.GameObject.Services.GroupService.Group(GroupType.Group, groups.Object);
                session.Character.Group.JoinGroup(session.Character);
                _sessions.Add(session);
            }

            _handler = new PjoinPacketHandler(new Mock<ILogger<PjoinPacketHandler>>().Object, new Mock<IBlacklistHub>().Object, World.Clock,
                new IdService<NosCore.GameObject.Services.GroupService.Group>(1), World.LogLanguageLocalizer, World.SessionRegistry,
                new Mock<GameObject.Services.GroupService.ICoupleBuffService>().Object, Respawns(), World.GroupLootService);
        }

        private static RespawnService Respawns() => new(new(), new(), new(), new RandomProvider());

        private Task SendAsync(int from, GroupRequestType type, long characterId) =>
            _handler.ExecuteAsync(new PjoinPacket { RequestType = type, CharacterId = characterId }, _sessions[from]);

        private Task SendAsync(int from, GroupRequestType type, int to) => SendAsync(from, type, _sessions[to].Character.CharacterId);

        private async Task PartyAsync(int leader, int member)
        {
            _sessions[leader].Character.GroupRequestCharacterIds.TryAdd(_sessions[member].Character.CharacterId, _sessions[member].Character.CharacterId);
            await SendAsync(member, GroupRequestType.Accepted, leader);
            foreach (var session in _sessions)
            {
                session.LastPackets.Clear();
            }
        }

        private void SharerOffered(int sharer, int member) =>
            _sessions[sharer].Character.ReturnPointShareCharacterIds.TryAdd(_sessions[member].Character.CharacterId, _sessions[member].Character.CharacterId);

        private Game18NConstString? LastInfo(int session) => _sessions[session].LastPackets.OfType<InfoiPacket>().LastOrDefault()?.Message;

        [TestMethod]
        public async Task InvitingSomeoneWhoIsNotOnlineDoesNothing()
        {
            await SendAsync(0, GroupRequestType.Invited, 999_999L);

            Assert.IsFalse(_sessions[0].LastPackets.Any());
            Assert.IsTrue(_sessions[0].Character.GroupRequestCharacterIds.IsEmpty);
        }

        [TestMethod]
        public async Task InvitingYourselfDoesNothing()
        {
            await SendAsync(0, GroupRequestType.Invited, 0);

            Assert.IsFalse(_sessions[0].LastPackets.Any());
            Assert.IsTrue(_sessions[0].Character.GroupRequestCharacterIds.IsEmpty);
        }

        [TestMethod]
        public async Task InvitingAMemberOfAFullPartyIsRefused()
        {
            await PartyAsync(0, 1);
            await PartyAsync(0, 2);

            await SendAsync(3, GroupRequestType.Invited, 0);

            Assert.AreEqual(Game18NConstString.GroupIsFull, LastInfo(3));
        }

        [TestMethod]
        public async Task TwoPartiesCannotInviteEachOther()
        {
            await PartyAsync(0, 1);
            await PartyAsync(2, 3);

            await SendAsync(0, GroupRequestType.Invited, 2);

            Assert.AreEqual(Game18NConstString.AlreadyInAnotherGroup, LastInfo(0));
            Assert.IsFalse(_sessions[2].LastPackets.OfType<Dlgi2Packet>().Any());
        }

        [TestMethod]
        public async Task SharingAPointWhileAloneAsksNobody()
        {
            Respawns().SetReturnPoint(_sessions[0].Character, 1, 80, 116);

            await SendAsync(0, GroupRequestType.Sharing, 0L);

            Assert.IsFalse(_sessions[0].LastPackets.Any());
        }

        [TestMethod]
        public async Task TakingAPointThatWasNotOfferedDoesNothing()
        {
            await PartyAsync(0, 1);
            Respawns().SetReturnPoint(_sessions[0].Character, 1, 80, 116);

            await SendAsync(1, GroupRequestType.AcceptedShare, 0);

            Assert.IsNull(Respawns().GetReturnPoint(_sessions[1].Character, 1));
            Assert.IsFalse(_sessions[1].LastPackets.Any());
        }

        [TestMethod]
        public async Task TakingAnOfferedPointAfterLeavingThePartyDoesNothing()
        {
            Respawns().SetReturnPoint(_sessions[0].Character, 1, 80, 116);
            SharerOffered(0, 1);

            await SendAsync(1, GroupRequestType.AcceptedShare, 0);

            Assert.IsNull(Respawns().GetReturnPoint(_sessions[1].Character, 1));
            Assert.IsFalse(_sessions[1].LastPackets.Any());
        }

        [TestMethod]
        public async Task TakingAnOfferedPointTheSharerNoLongerHasIsRefused()
        {
            await PartyAsync(0, 1);
            SharerOffered(0, 1);

            await SendAsync(1, GroupRequestType.AcceptedShare, 0);

            Assert.AreEqual(Game18NConstString.CantSharePoint, LastInfo(1));
        }

        [TestMethod]
        public async Task RefusingASharedPointTellsBothSides()
        {
            await PartyAsync(0, 1);
            SharerOffered(0, 1);

            await SendAsync(1, GroupRequestType.DeclinedShare, 0);

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.RefusedSharePointOfReturn },
                _sessions[1].LastPackets.OfType<MsgiPacket>().Single());
            PacketAssert.AreEqual(new Msgi2Packet
            {
                Type = MessageType.Default,
                Message = Game18NConstString.SomeoneRefusedToSharePointOfReturn,
                ArgumentType = 1,
                Game18NArguments = { _sessions[1].Character.Name ?? "" }
            }, _sessions[0].LastPackets.OfType<Msgi2Packet>().Single());
            Assert.IsTrue(_sessions[0].Character.ReturnPointShareCharacterIds.IsEmpty);
        }

        [TestMethod]
        public async Task RefusingAPointThatWasNotOfferedDoesNothing()
        {
            await PartyAsync(0, 1);

            await SendAsync(1, GroupRequestType.DeclinedShare, 0);

            Assert.IsFalse(_sessions[0].LastPackets.Any());
            Assert.IsFalse(_sessions[1].LastPackets.Any());
        }
    }
}
