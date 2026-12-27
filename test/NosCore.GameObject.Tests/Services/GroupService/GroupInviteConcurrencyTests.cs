//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core.Services.IdService;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.BlacklistHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Networking.SessionGroup;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using GroupOfPlayers = NosCore.GameObject.Services.GroupService.Group;

namespace NosCore.GameObject.Tests.Services.GroupService
{
    [TestClass]
    public class GroupInviteConcurrencyTests
    {
        private TestWorld World;
        private const int Contenders = 6;

        private readonly List<ClientSession> _sessions = new();
        private GroupInviteService _invites;
        private GroupLeaveService _leaves;
        private IIdService<GroupOfPlayers> _groupIds;
        private ISessionGroupFactory _groups;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            for (var i = 0; i < Contenders + 2; i++)
            {
                _sessions.Add(await World.CreateSessionAsync());
            }

            var groups = new Mock<ISessionGroupFactory>();
            groups.Setup(g => g.Create()).Returns(() => new Mock<ISessionGroup>().Object);
            _groups = groups.Object;
            _groupIds = World.Freeze<IIdService<GroupOfPlayers>>();
            _leaves = World.Create<GroupLeaveService>();
            _invites = World.UseReal<IGroupLootService, GroupLootService>().Create<GroupInviteService>();
        }

        private void EveryoneAlone()
        {
            foreach (var session in _sessions)
            {
                session.Character.Group = new GroupOfPlayers(GroupType.Group, _groups);
                session.Character.Group.JoinGroup(session.Character);
                session.Character.GroupRequestCharacterIds.Clear();
            }

            _groupIds.Items.Clear();
        }

        private void Invites(ClientSession inviter, ClientSession invited) =>
            _invites.RegisterInvite(inviter.Character, invited.Character);

        private Task AcceptsAsync(ClientSession invited, ClientSession inviter) =>
            _invites.AcceptAsync(invited.Character, inviter.Character);

        private async Task EveryoneAcceptsAtOnceAsync(ClientSession inviter, IEnumerable<ClientSession> invited)
        {
            var accepting = invited.ToList();
            using var start = new Barrier(accepting.Count);
            await Task.WhenAll(accepting.Select(session => Task.Run(() =>
            {
                start.SignalAndWait();
                return AcceptsAsync(session, inviter);
            })));
        }

        [TestMethod]
        public async Task AcceptsAtOnceNeverOverfillAGroup()
        {
            for (var round = 0; round < 200; round++)
            {
                EveryoneAlone();
                var leader = _sessions[0];
                Invites(leader, _sessions[1]);
                await AcceptsAsync(_sessions[1], leader);
                var contenders = _sessions.Skip(2).ToList();
                contenders.ForEach(contender => Invites(leader, contender));

                await EveryoneAcceptsAtOnceAsync(leader, contenders);

                Assert.AreEqual((int)GroupType.Group, leader.Character.Group.Count, $"round {round}");
            }
        }

        [TestMethod]
        public async Task AcceptsAtOncePutTheInviterInOneGroup()
        {
            for (var round = 0; round < 200; round++)
            {
                EveryoneAlone();
                var leader = _sessions[0];
                var contenders = _sessions.Skip(1).ToList();
                contenders.ForEach(contender => Invites(leader, contender));

                await EveryoneAcceptsAtOnceAsync(leader, contenders);

                var groupsHoldingTheLeader = _sessions.Skip(1)
                    .Select(s => s.Character.Group)
                    .Distinct()
                    .Count(g => g.ContainsKey(new Tuple<NosCore.Shared.Enumerations.VisualType, long>(
                        leader.Character.VisualType, leader.Character.VisualId)));
                Assert.AreEqual(1, groupsHoldingTheLeader, $"round {round}");
                Assert.IsTrue(leader.Character.Group.Count <= (int)GroupType.Group, $"round {round}");
            }
        }

        private void Grouped(params ClientSession[] members)
        {
            var group = new GroupOfPlayers(GroupType.Group, _groups) { GroupId = _groupIds.GetNextId() };
            _groupIds.Items[group.GroupId] = group;
            foreach (var member in members)
            {
                member.Character.JoinGroup(group);
            }
        }

        private static Task AtOnceAsync(params Func<Task>[] actions)
        {
            var start = new Barrier(actions.Length);
            return Task.WhenAll(actions.Select(action => Task.Run(() =>
            {
                start.SignalAndWait();
                return action();
            })));
        }

        private static bool IsIn(ClientSession member, ClientSession other) =>
            member.Character.Group.IsMember(other.Character.CharacterId);

        [TestMethod]
        public async Task TwoOfThreeLeavingAtOnceEndTheParty()
        {
            for (var round = 0; round < 200; round++)
            {
                EveryoneAlone();
                var (first, second, last) = (_sessions[0], _sessions[1], _sessions[2]);
                Grouped(first, second, last);
                last.LastPackets.Clear();

                await AtOnceAsync(() => _leaves.LeaveAsync(first.Character), () => _leaves.LeaveAsync(second.Character));

                Assert.IsTrue(new[] { first, second, last }.All(s => s.Character.Group.Count == 1), $"round {round}");
                Assert.AreEqual(1, last.LastPackets.OfType<MsgiPacket>()
                    .Count(p => p.Message == Game18NConstString.PartyDisbanded), $"round {round}");
                Assert.IsEmpty(_groupIds.Items, $"round {round}");
            }
        }

        [TestMethod]
        public async Task AnOldInvitationCannotBringSomeoneIntoTheInvitersNewParty()
        {
            EveryoneAlone();
            var (inviter, invited, leader, leaver) = (_sessions[0], _sessions[1], _sessions[2], _sessions[3]);
            Grouped(leader, leaver);
            Invites(inviter, invited);
            Invites(leader, inviter);
            await AcceptsAsync(inviter, leader);
            await _leaves.LeaveAsync(leaver.Character);

            await AcceptsAsync(invited, inviter);

            Assert.AreSame(leader.Character.Group, inviter.Character.Group);
            Assert.AreEqual(2, leader.Character.Group.Count);
            Assert.AreEqual(1, invited.Character.Group.Count);
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task AnOldInvitationCannotBringTheSenderIntoTheRecipientsNewParty(bool recipientLeads)
        {
            EveryoneAlone();
            var (sender, recipient, other) = (_sessions[0], _sessions[1], _sessions[2]);
            Invites(sender, recipient);
            var (leader, member) = recipientLeads ? (recipient, other) : (other, recipient);
            Invites(leader, member);
            await AcceptsAsync(member, leader);

            await AcceptsAsync(recipient, sender);

            Assert.AreEqual(1, sender.Character.Group.Count);
            Assert.AreEqual(2, recipient.Character.Group.Count);
            Assert.AreSame(other.Character.Group, recipient.Character.Group);
        }

        [TestMethod]
        public async Task BothInvitationsSentWhileSoloCanFillThePartyTheSenderLeads()
        {
            EveryoneAlone();
            var (sender, first, second) = (_sessions[0], _sessions[1], _sessions[2]);
            Invites(sender, first);
            Invites(sender, second);
            await AcceptsAsync(first, sender);

            await AcceptsAsync(second, sender);

            Assert.AreEqual(3, sender.Character.Group.Count);
            Assert.AreSame(sender.Character.Group, first.Character.Group);
            Assert.AreSame(sender.Character.Group, second.Character.Group);
            Assert.AreEqual(sender.Character.CharacterId, sender.Character.Group.LeaderId);
        }

        [TestMethod]
        public async Task TheInviterStillHearsARefusalAfterLeavingTheParty()
        {
            EveryoneAlone();
            var (sender, recipient, other) = (_sessions[0], _sessions[1], _sessions[2]);
            Grouped(sender, other);
            Invites(sender, recipient);
            await _leaves.LeaveAsync(sender.Character);

            await _invites.DeclineAsync(recipient.Character, sender.Character);

            var refusal = sender.LastPackets.OfType<Sayi2Packet>().Single(p => p.Message == Game18NConstString.GroupInviteRejected);
            Assert.AreEqual(recipient.Character.Name, refusal.Game18NArguments.Single()?.ToString());
        }

        [TestMethod]
        public async Task ReturningToSoloDoesNotBringBackAnOldInvitation()
        {
            EveryoneAlone();
            var (sender, recipient, other) = (_sessions[0], _sessions[1], _sessions[2]);
            Invites(sender, recipient);
            Invites(other, recipient);
            await AcceptsAsync(recipient, other);
            Assert.AreSame(other.Character.Group, recipient.Character.Group);
            await _leaves.LeaveAsync(recipient.Character);

            await AcceptsAsync(recipient, sender);

            Assert.AreEqual(1, recipient.Character.Group.Count);
            Assert.AreEqual(1, sender.Character.Group.Count);
            Invites(sender, recipient);
            await AcceptsAsync(recipient, sender);
            Assert.AreSame(sender.Character.Group, recipient.Character.Group);
        }

        [TestMethod]
        public async Task TheMembersCanBeReadWhileOneLeaves()
        {
            EveryoneAlone();
            var (leader, leaver) = (_sessions[0].Character, _sessions[1].Character);
            Grouped(_sessions[0], _sessions[1]);
            var group = leader.Group;

            var read = false;
            var leaving = Task.Run(() =>
            {
                while (!Volatile.Read(ref read))
                {
                    group.LeaveGroup(leaver);
                    group.JoinGroup(leaver);
                }
            });
            try
            {
                for (var i = 0; i < 100_000; i++)
                {
                    Assert.AreEqual(leader.CharacterId, group.MemberIdsInJoiningOrder.ToList()[0]);
                }
            }
            finally
            {
                Volatile.Write(ref read, true);
                await leaving;
            }
        }

        [TestMethod]
        public async Task JoiningAPartyThatEndsAtTheSameMomentLeavesNobodyHalfIn()
        {
            for (var round = 0; round < 200; round++)
            {
                EveryoneAlone();
                var (leader, leaver, joiner) = (_sessions[0], _sessions[1], _sessions[2]);
                Grouped(leader, leaver);
                var party = leader.Character.Group;
                Invites(leader, joiner);

                await AtOnceAsync(() => _leaves.LeaveAsync(leaver.Character), () => AcceptsAsync(joiner, leader));

                Assert.AreEqual(1, leaver.Character.Group.Count, $"round {round}");
                if (party.IsEmpty)
                {
                    Assert.AreEqual(1, leader.Character.Group.Count, $"round {round}");
                    Assert.AreEqual(1, joiner.Character.Group.Count, $"round {round}");
                    Assert.IsEmpty(_groupIds.Items, $"round {round}");
                    continue;
                }

                Assert.AreSame(party, leader.Character.Group, $"round {round}");
                Assert.AreSame(leader.Character.Group, joiner.Character.Group, $"round {round}");
                Assert.IsTrue(IsIn(leader, joiner) && IsIn(leader, leader), $"round {round}");
                Assert.AreSame(leader.Character.Group, _groupIds.Items.Values.Single(), $"round {round}");
            }
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task AnInviteAnsweredOnceARaidTeamIsOpenIsIgnored(bool inviterOpensTheTeam)
        {
            EveryoneAlone();
            var (inviter, invited) = (_sessions[0], _sessions[1]);
            Invites(inviter, invited);
            var opener = inviterOpensTheTeam ? inviter : invited;
            var team = new GroupOfPlayers(GroupType.Team, _groups) { GroupId = 12 };
            opener.Character.JoinGroup(team);

            await AcceptsAsync(invited, inviter);

            Assert.AreSame(team, opener.Character.Group);
            Assert.AreEqual(1, team.Count);
            Assert.AreEqual(12, team.GroupId);
            Assert.AreEqual(1, inviter.Character.Group.Count);
            Assert.AreEqual(1, invited.Character.Group.Count);
        }

        [TestMethod]
        public async Task AcceptingSomeoneWhoIsLeavingTheWorldFormsNoParty()
        {
            EveryoneAlone();
            var (inviter, invited) = (_sessions[0], _sessions[1]);
            Invites(inviter, invited);
            inviter.Character.IsDisconnecting = true;

            await AcceptsAsync(invited, inviter);

            Assert.AreEqual(1, invited.Character.Group.Count);
            Assert.AreEqual(1, inviter.Character.Group.Count);
        }
    }
}
