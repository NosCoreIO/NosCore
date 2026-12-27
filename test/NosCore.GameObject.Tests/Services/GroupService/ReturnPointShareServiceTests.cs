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
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService;
using NosCore.Networking;
using NosCore.Networking.SessionGroup;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.Packets;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.GroupService
{
    [TestClass]
    public class ReturnPointShareServiceTests
    {
        private TestWorld World;
        private readonly List<ClientSession> _sessions = new();
        private ReturnPointShareService _shares;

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

            _shares = World.UseReal<IRespawnService, RespawnService>().Create<ReturnPointShareService>();
        }

        private static RespawnService Respawns() => new(new(), new(), new(), Mock.Of<IMapInstanceAccessorService>(), new RandomProvider());

        private void Party(int leader, int member) =>
            _sessions[member].Character.JoinGroup(_sessions[leader].Character.Group);

        private void SharerOffered(int sharer, int member) =>
            _sessions[sharer].Character.ReturnPointShareCharacterIds.TryAdd(_sessions[member].Character.CharacterId, _sessions[member].Character.CharacterId);

        private Game18NConstString? LastInfo(int session) => _sessions[session].LastPackets.OfType<InfoiPacket>().LastOrDefault()?.Message;

        [TestMethod]
        public async Task AcceptingASharedPointOfReturnTakesTheSharersOne()
        {
            Party(0, 1);
            Respawns().SetReturnPoint(_sessions[0].Character, 1, 80, 116);

            await _shares.ShareAsync(_sessions[0].Character);
            await _shares.AcceptAsync(_sessions[1].Character, _sessions[0].Character);

            Assert.AreEqual(((short)1, (short)80, (short)116), Respawns().GetReturnPoint(_sessions[1].Character, 1));
        }

        [TestMethod]
        public async Task TheOneWhoTakesASharedPointReadsItAcrossTheScreen()
        {
            Party(0, 1);
            Respawns().SetReturnPoint(_sessions[0].Character, 1, 80, 116);

            await _shares.ShareAsync(_sessions[0].Character);
            await _shares.AcceptAsync(_sessions[1].Character, _sessions[0].Character);

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.ChangedSamePointOfReturn },
                _sessions[1].LastPackets.OfType<MsgiPacket>().Last());
        }

        [TestMethod]
        public async Task SharingAPointOfReturnInvitesNobodyIntoTheParty()
        {
            Party(0, 1);
            Respawns().SetReturnPoint(_sessions[0].Character, 1, 80, 116);

            await _shares.ShareAsync(_sessions[0].Character);

            Assert.IsTrue(_sessions[0].Character.GroupRequestCharacterIds.IsEmpty);
            Assert.AreEqual(Game18NConstString.ConfirmSetPointOfReturn, _sessions[1].LastPackets.OfType<Dlgi2Packet>().Single().Question);
        }

        [TestMethod]
        public async Task SharingWithoutAPointOfReturnAsksNobody()
        {
            Party(0, 1);

            await _shares.ShareAsync(_sessions[0].Character);

            Assert.AreEqual(Game18NConstString.CantSharePoint, LastInfo(0));
            Assert.IsFalse(_sessions[1].LastPackets.OfType<Dlgi2Packet>().Any());
        }

        [TestMethod]
        public async Task SharingAPointWhileAloneAsksNobody()
        {
            Respawns().SetReturnPoint(_sessions[0].Character, 1, 80, 116);

            await _shares.ShareAsync(_sessions[0].Character);

            Assert.IsFalse(_sessions[0].LastPackets.Any());
        }

        [TestMethod]
        public async Task TakingAPointThatWasNotOfferedDoesNothing()
        {
            Party(0, 1);
            Respawns().SetReturnPoint(_sessions[0].Character, 1, 80, 116);

            await _shares.AcceptAsync(_sessions[1].Character, _sessions[0].Character);

            Assert.IsNull(Respawns().GetReturnPoint(_sessions[1].Character, 1));
            Assert.IsFalse(_sessions[1].LastPackets.Any());
        }

        [TestMethod]
        public async Task TakingAnOfferedPointAfterLeavingThePartyDoesNothing()
        {
            Respawns().SetReturnPoint(_sessions[0].Character, 1, 80, 116);
            SharerOffered(0, 1);

            await _shares.AcceptAsync(_sessions[1].Character, _sessions[0].Character);

            Assert.IsNull(Respawns().GetReturnPoint(_sessions[1].Character, 1));
            Assert.IsFalse(_sessions[1].LastPackets.Any());
        }

        [TestMethod]
        public async Task TakingAnOfferedPointFromAnotherPartyDoesNothing()
        {
            Party(0, 2);
            Party(3, 1);
            Respawns().SetReturnPoint(_sessions[0].Character, 1, 80, 116);
            SharerOffered(0, 1);

            await _shares.AcceptAsync(_sessions[1].Character, _sessions[0].Character);

            Assert.IsNull(Respawns().GetReturnPoint(_sessions[1].Character, 1));
            Assert.IsFalse(_sessions[1].LastPackets.Any());
        }

        [TestMethod]
        public async Task TakingAnOfferedPointTheSharerNoLongerHasIsRefused()
        {
            Party(0, 1);
            SharerOffered(0, 1);

            await _shares.AcceptAsync(_sessions[1].Character, _sessions[0].Character);

            Assert.AreEqual(Game18NConstString.CantSharePoint, LastInfo(1));
        }

        [TestMethod]
        public async Task RefusingASharedPointTellsBothSides()
        {
            Party(0, 1);
            SharerOffered(0, 1);

            await _shares.DeclineAsync(_sessions[1].Character, _sessions[0].Character);

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.RefusedSharePointOfReturn },
                _sessions[1].LastPackets.OfType<MsgiPacket>().Single());
            PacketAssert.AreEqual(new Msgi2Packet
            {
                Type = MessageType.Default,
                Message = Game18NConstString.SomeoneRefusedToSharePointOfReturn,
                ArgumentType = 1,
                Game18NArguments = new Game18NArguments(1) { _sessions[1].Character.Name ?? "" }
            }, _sessions[0].LastPackets.OfType<Msgi2Packet>().Single());
            Assert.IsTrue(_sessions[0].Character.ReturnPointShareCharacterIds.IsEmpty);
        }

        [TestMethod]
        public async Task RefusingAPointThatWasNotOfferedDoesNothing()
        {
            Party(0, 1);

            await _shares.DeclineAsync(_sessions[1].Character, _sessions[0].Character);

            Assert.IsFalse(_sessions[0].LastPackets.Any());
            Assert.IsFalse(_sessions[1].LastPackets.Any());
        }
    }
}
