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
using NosCore.GameObject.Services.BattleService;
using NosCore.Networking;
using NosCore.Networking.SessionGroup;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.TalentArenaService;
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
    public class GroupInviteEdgeCaseTests
    {
        private TestWorld World;
        private readonly List<ClientSession> _sessions = new();
        private GroupInviteService _invites;
        private Mock<ITalentArenaService> _talentArena;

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

            _talentArena = World.Freeze<Mock<ITalentArenaService>>();
            _invites = World.UseReal<IGroupLootService, GroupLootService>().Create<GroupInviteService>();
        }

        private Task InviteAsync(int from, int to) => _invites.InviteAsync(_sessions[from].Character, _sessions[to].Character);

        private async Task PartyAsync(int leader, int member)
        {
            _sessions[leader].Character.GroupRequestCharacterIds.TryAdd(_sessions[member].Character.CharacterId, World.Clock.GetCurrentInstant());
            await _invites.AcceptAsync(_sessions[member].Character, _sessions[leader].Character);
            foreach (var session in _sessions)
            {
                session.LastPackets.Clear();
            }
        }

        private Game18NConstString? LastInfo(int session) => _sessions[session].LastPackets.OfType<InfoiPacket>().LastOrDefault()?.Message;

        [TestMethod]
        public async Task InvitingYourselfDoesNothing()
        {
            await InviteAsync(0, 0);

            Assert.IsFalse(_sessions[0].LastPackets.Any());
            Assert.IsTrue(_sessions[0].Character.GroupRequestCharacterIds.IsEmpty);
        }

        [TestMethod]
        public async Task InvitingAMemberOfAFullPartyIsRefused()
        {
            await PartyAsync(0, 1);
            await PartyAsync(0, 2);

            await InviteAsync(3, 0);

            Assert.AreEqual(Game18NConstString.GroupIsFull, LastInfo(3));
        }

        [TestMethod]
        public async Task InvitingAMemberOfOnesOwnPartyIsRefused()
        {
            await PartyAsync(0, 1);

            await InviteAsync(0, 1);

            Assert.AreEqual(Game18NConstString.AlreadyInGroup, LastInfo(0));
            Assert.IsFalse(_sessions[1].LastPackets.OfType<Dlgi2Packet>().Any());
        }

        [TestMethod]
        public async Task TwoPartiesCannotInviteEachOther()
        {
            await PartyAsync(0, 1);
            await PartyAsync(2, 3);

            await InviteAsync(0, 2);

            Assert.AreEqual(Game18NConstString.AlreadyInAnotherGroup, LastInfo(0));
            Assert.IsFalse(_sessions[2].LastPackets.OfType<Dlgi2Packet>().Any());
        }

        private void Registers(int session)
        {
            var registrant = _sessions[session].Character.CharacterId;
            _talentArena.Setup(a => a.IsRegistered(registrant)).Returns(true);
        }

        [TestMethod]
        public async Task APlayerRegisteredForTheArenaOfTalentsCannotInvite()
        {
            Registers(0);

            await InviteAsync(0, 1);

            Assert.AreEqual(Game18NConstString.CantPartyDuringQueue, LastInfo(0));
            Assert.IsFalse(_sessions[1].LastPackets.OfType<Dlgi2Packet>().Any());
        }

        [TestMethod]
        public async Task APlayerRegisteredForTheArenaOfTalentsCannotBeInvited()
        {
            Registers(1);

            await InviteAsync(0, 1);

            Assert.AreEqual(Game18NConstString.CannotJoinParty, LastInfo(0));
            Assert.IsFalse(_sessions[1].LastPackets.OfType<Dlgi2Packet>().Any());
        }

        [TestMethod]
        public async Task AFighterInAnArenaMatchCannotInvite()
        {
            _sessions[0].Character.TalentArenaTeam = ArenaTeamType.Zenas;

            await InviteAsync(0, 1);

            Assert.AreEqual(Game18NConstString.NoGroupInBattle, LastInfo(0));
        }

        [TestMethod]
        [DataRow(0, Game18NConstString.CannotJoinParty)]
        [DataRow(1, Game18NConstString.CantPartyDuringQueue)]
        public async Task RegisteringAfterTheInviteRefusesTheParty(int registrant, Game18NConstString expected)
        {
            await InviteAsync(0, 1);
            Registers(registrant);

            await _invites.AcceptAsync(_sessions[1].Character, _sessions[0].Character);

            Assert.AreEqual(expected, LastInfo(1));
            Assert.AreEqual(1, _sessions[1].Character.Group.Count);
        }
    }
}
