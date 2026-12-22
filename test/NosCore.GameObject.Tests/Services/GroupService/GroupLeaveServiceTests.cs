//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core.Services.IdService;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.GroupService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.GroupService
{
    [TestClass]
    public class GroupLeaveServiceTests
    {
        private TestWorld World;
        private readonly List<ClientSession> Players = [];
        private Mock<ICoupleBuffService> CoupleBuffs;
        private IIdService<Group> GroupIds;
        private GroupLeaveService Service;
        private Group TheGroup;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            for (var i = 0; i < 3; i++)
            {
                Players.Add(await World.CreateSessionAsync());
            }

            CoupleBuffs = World.Freeze<Mock<ICoupleBuffService>>();
            GroupIds = World.Freeze<IIdService<Group>>();
            Service = World.Create<GroupLeaveService>();
        }

        [TestMethod]
        public async Task LeavingAloneChangesNothing()
        {
            await new Spec("Leaving alone changes nothing")
                .WhenAsync(Player_LeavesAsync, 0)
                .Then(Player_ShouldBeAlone, 0)
                .And(NoCoupleBuffShouldBeRefreshed)
                .And(NobodyShouldHearOfADisbanding)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastTwoMembersEndTheGroup()
        {
            await new Spec("The last two members end the group")
                .Given(Players_AreGroupedAs_, 2, GroupType.Group)
                .WhenAsync(Player_LeavesAsync, 1)
                .Then(Player_ShouldBeAlone, 0)
                .And(Player_ShouldBeAlone, 1)
                .And(Player_ShouldHearOfTheDisbanding, 0)
                .And(Player_ShouldNotHearOfTheDisbanding, 1)
                .And(TheGroupIdShouldBeReleased)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRemainingMemberSeesItsSoloPanelBeforeTheDisbandingLine()
        {
            await new Spec("The member left behind gets its solo party panel before the disbanding line")
                .Given(Players_AreGroupedAs_, 2, GroupType.Group)
                .WhenAsync(Player_LeavesAsync, 1)
                .Then(Player_ShouldGetItsSoloPinitBeforeTheDisbandingLine, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheCoupleBuffIsRefreshedForEveryFormerMember()
        {
            await new Spec("The couple buff is refreshed for every former member")
                .Given(Players_AreGroupedAs_, 3, GroupType.Group)
                .WhenAsync(Player_LeavesAsync, 2)
                .Then(TheCoupleBuffShouldBeRefreshedFor_Players, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALeavingLeaderHandsTheGroupToTheNextMember()
        {
            await new Spec("A leaving leader hands the group to the next member")
                .Given(Players_AreGroupedAs_, 3, GroupType.Group)
                .WhenAsync(Player_LeavesAsync, 0)
                .Then(Player_ShouldBeAlone, 0)
                .And(Player_ShouldLead, 1)
                .And(Player_ShouldBeToldItLeads, 1)
                .And(Player_ShouldNotBeToldItLeads, 2)
                .And(Player_ShouldSeeAGroupOf_, 1, 2)
                .And(Player_ShouldSeeAGroupOf_, 2, 2)
                .And(Player_ShouldSeeAGroupOf_, 0, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberLeavingKeepsTheLeader()
        {
            await new Spec("A member leaving keeps the leader")
                .Given(Players_AreGroupedAs_, 3, GroupType.Group)
                .WhenAsync(Player_LeavesAsync, 2)
                .Then(Player_ShouldLead, 0)
                .And(Player_ShouldNotBeToldItLeads, 0)
                .And(Player_ShouldNotBeToldItLeads, 1)
                .And(NobodyShouldHearOfADisbanding)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATeamLeaderLeavingStillHandsTheTeamOn()
        {
            await new Spec("A team leader leaving still hands the team on")
                .Given(Players_AreGroupedAs_, 3, GroupType.Team)
                .WhenAsync(Player_LeavesAsync, 0)
                .Then(Player_ShouldLead, 1)
                .And(Player_ShouldBeToldItLeads, 1)
                .And(Player_ShouldBeAlone, 0)
                .ExecuteAsync();
        }

        private void Players_AreGroupedAs_(int count, GroupType type)
        {
            TheGroup = new Group(type, World.SessionGroupFactory) { GroupId = GroupIds.GetNextId() };
            GroupIds.Items[TheGroup.GroupId] = TheGroup;
            foreach (var player in Players.Take(count))
            {
                player.Character.Group = TheGroup;
                TheGroup.JoinGroup(player.Character);
                player.LastPackets.Clear();
            }
        }

        private Task Player_LeavesAsync(int index) => Service.LeaveAsync(Players[index].Character);

        private void Player_ShouldBeAlone(int index) => Assert.AreEqual(1, Players[index].Character.Group.Count);

        private void Player_ShouldLead(int index) =>
            Assert.IsTrue(Players[index].Character.Group.IsGroupLeader(Players[index].Character.CharacterId));

        private IEnumerable<InfoiPacket> LeaderNotices(int index) => Players[index].LastPackets.OfType<InfoiPacket>()
            .Where(p => p.Message == Game18NConstString.YouAreNowGroupLeader);

        private void Player_ShouldBeToldItLeads(int index) => Assert.AreEqual(1, LeaderNotices(index).Count());

        private void Player_ShouldNotBeToldItLeads(int index) => Assert.IsFalse(LeaderNotices(index).Any());

        private void Player_ShouldSeeAGroupOf_(int index, int size) =>
            Assert.AreEqual(size, Players[index].LastPackets.OfType<PinitPacket>().Last().GroupSize);

        private IEnumerable<MsgiPacket> DisbandNotices(int index) => Players[index].LastPackets.OfType<MsgiPacket>()
            .Where(p => p.Message == Game18NConstString.PartyDisbanded);

        private void Player_ShouldGetItsSoloPinitBeforeTheDisbandingLine(int index)
        {
            var packets = Players[index].LastPackets.ToList();
            var disbanding = packets.FindIndex(p => p is MsgiPacket { Message: Game18NConstString.PartyDisbanded });
            Assert.IsTrue(disbanding > packets.FindLastIndex(p => p is PinitPacket { GroupSize: 0 }), "solo pinit first");
        }

        private void Player_ShouldHearOfTheDisbanding(int index) => Assert.AreEqual(1, DisbandNotices(index).Count());

        private void Player_ShouldNotHearOfTheDisbanding(int index) => Assert.IsFalse(DisbandNotices(index).Any());

        private void NobodyShouldHearOfADisbanding() =>
            Assert.IsFalse(Enumerable.Range(0, Players.Count).Any(i => DisbandNotices(i).Any()));

        private void TheGroupIdShouldBeReleased() => Assert.IsFalse(GroupIds.Items.ContainsKey(TheGroup.GroupId));

        private void NoCoupleBuffShouldBeRefreshed() =>
            CoupleBuffs.Verify(s => s.RefreshAsync(It.IsAny<IEnumerable<PlayerComponentBundle>>()), Times.Never);

        private void TheCoupleBuffShouldBeRefreshedFor_Players(int count)
        {
            var refreshed = CoupleBuffs.Invocations.Single(i => i.Method.Name == nameof(ICoupleBuffService.RefreshAsync));
            var members = ((IEnumerable<PlayerComponentBundle>?)refreshed.Arguments[0]).NotNull().Select(m => m.CharacterId).Order();
            CollectionAssert.AreEqual(Players.Take(count).Select(p => p.Character.CharacterId).Order().ToList(), members.ToList());
        }
    }
}
