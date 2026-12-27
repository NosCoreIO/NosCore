//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core.Services.IdService;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.GroupService;
using NosCore.Networking.SessionGroup;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests
{
    [TestClass]
    public class GroupTests
    {
        private TestWorld World;
        private Group Group;
        private List<ClientSession> Sessions;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Group = new Group(GroupType.Group, World.SessionGroupFactory)
            {
                GroupId = new IdService<Group>(1).GetNextId()
            };
            Sessions = new List<ClientSession>();
        }

        private async Task<ClientSession> CreateCharacterAsync()
        {
            var session = await World.CreateSessionAsync();
            Sessions.Add(session);
            return session;
        }

        [TestMethod]
        public async Task AddingSinglePlayerToGroupShouldNotFormFullGroup()
        {
            await new Spec("Adding single player to group should not form full group")
                .WhenAsync(ASinglePlayerJoins)
                .Then(GroupShouldNotHave_Members, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RemovingOnlyPlayerShouldLeaveGroupEmpty()
        {
            await new Spec("Removing only player should leave group empty")
                .GivenAsync(AGroupWithOnePlayer)
                .When(ThePlayerLeaves)
                .Then(GroupShouldBeEmpty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMemberListAndTheBarsGiveEachMemberTheSamePlace()
        {
            await new Spec("A member holds the place of its joining in the member list and in the bars alike")
                .GivenAsync(ThreePlayersJoinLastCreatedFirst)
                .Then(TheMemberListShouldFollowTheJoiningOrder)
                .And(TheBarsShouldUseThePlacesOfTheMemberList)
                .ExecuteAsync();
        }

        private async Task ThreePlayersJoinLastCreatedFirst()
        {
            var created = new[] { await CreateCharacterAsync(), await CreateCharacterAsync(), await CreateCharacterAsync() };
            foreach (var session in created.Reverse())
            {
                Group.JoinGroup(session.Character);
            }
        }

        private void TheMemberListShouldFollowTheJoiningOrder() =>
            CollectionAssert.AreEqual(
                Sessions.AsEnumerable().Reverse().Select(s => s.Character.VisualId).ToList(),
                Group.GenerateMemberList().Select(m => m.VisualId).ToList());

        private void TheBarsShouldUseThePlacesOfTheMemberList()
        {
            CollectionAssert.AreEqual(new[] { 2, 3, 4 }, Group.GenerateMemberList().Select(m => m.GroupPosition).ToArray());
            CollectionAssert.AreEqual(
                Group.GenerateMemberList().Select(m => (m.VisualId, m.GroupPosition)).ToList(),
                Group.GeneratePst().Select(bar => (bar.VisualId, bar.GroupOrder)).ToList());
        }

        [TestMethod]
        public async Task ThoseWhoStayKeepTheirPlaceAndANewMemberTakesTheEmptyOne()
        {
            await new Spec("Those who stay keep their place and a new member takes the empty one")
                .GivenAsync(ThreePlayersJoin)
                .When(Member_Leaves, 1)
                .Then(ThePlacesShouldBe_, new[] { (0, 2), (2, 4) })
                .WhenAsync(AnotherPlayerJoins)
                .Then(ThePlacesShouldBe_, new[] { (0, 2), (3, 3), (2, 4) })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANewLeaderTakesTheLeadersPlaceAndTheOthersKeepTheirs()
        {
            await new Spec("A new leader takes the leader's place and the others keep theirs")
                .GivenAsync(ThreePlayersJoin)
                .When(Member_Leaves, 0)
                .Then(ThePlacesShouldBe_, new[] { (1, 2), (2, 4) })
                .ExecuteAsync();
        }

        private async Task ThreePlayersJoin()
        {
            for (var i = 0; i < 3; i++)
            {
                await AnotherPlayerJoins();
            }
        }

        private async Task AnotherPlayerJoins() => Group.JoinGroup((await CreateCharacterAsync()).Character);

        private void Member_Leaves(int member) => Group.LeaveGroup(Sessions[member].Character);

        private void ThePlacesShouldBe_((int Member, int Place)[] places) =>
            CollectionAssert.AreEqual(
                places.Select(p => (Sessions[p.Member].Character.VisualId, p.Place)).ToList(),
                Group.GenerateMemberList().Select(m => (m.VisualId, m.GroupPosition)).ToList());

        [TestMethod]
        public async Task LeaderShouldTransferWhenOriginalLeaderLeaves()
        {
            await new Spec("Leader should transfer when original leader leaves")
                .GivenAsync(AFullGroupWithALeader)
                .Then(GroupShouldBeFullAndHaveALeader)
                .When(TheLeaderLeaves)
                .Then(LeadershipShouldTransferToNextMember)
                .ExecuteAsync();
        }

        private async Task ASinglePlayerJoins()
        {
            var session = await CreateCharacterAsync();
            Group.JoinGroup(session.Character);
        }

        private void GroupShouldNotHave_Members(int value)
        {
            Assert.IsFalse(Group.Count == 2);
        }

        private async Task AGroupWithOnePlayer()
        {
            var session = await CreateCharacterAsync();
            Group.JoinGroup(session.Character);
        }

        private void ThePlayerLeaves()
        {
            var player = Group.ElementAt(0).Value.Item2;
            Group.LeaveGroup(player);
        }

        private void GroupShouldBeEmpty()
        {
            Assert.AreEqual(0, Group.Count);
        }

        private async Task AFullGroupWithALeader()
        {
            for (var i = 0; i < (long)Group.Type; i++)
            {
                var session = await CreateCharacterAsync();
                Group.JoinGroup(session.Character);
            }
        }

        private void GroupShouldBeFullAndHaveALeader()
        {
            Assert.IsTrue(Group.IsGroupFull);
            Assert.IsTrue(Group.IsGroupLeader(Group.ElementAt(0).Value.Item2.VisualId));
        }

        private void TheLeaderLeaves()
        {
            Group.LeaveGroup(Group.ElementAt(0).Value.Item2);
        }

        private void LeadershipShouldTransferToNextMember()
        {
            Assert.IsFalse(Group.IsGroupFull);
            Assert.IsTrue(Group.IsGroupLeader(Group.ElementAt(1).Value.Item2.VisualId));
        }
    }
}
