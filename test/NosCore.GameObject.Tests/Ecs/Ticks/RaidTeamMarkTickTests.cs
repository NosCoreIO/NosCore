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
using NodaTime;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Ticks;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Ecs.Ticks
{
    [TestClass]
    public class RaidTeamMarkTickTests
    {
        private TestWorld World;
        private MapInstance _map;
        private ClientSession _leader;
        private ClientSession _member;
        private ClientSession _outsider;
        private Group _team;
        private readonly RaidTeamMarkTick _tick = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _map = World.GetBaseMap(0);
            _leader = await World.CreateSessionAsync();
            _member = await World.CreateSessionAsync();
            _outsider = await World.CreateSessionAsync();
            _team = new Group(GroupType.Team, World.SessionGroupFactory) { Raid = new ScriptedInstance() };
            foreach (var session in new[] { _leader, _member, _outsider })
            {
                session.Character.MapInstance = _map;
            }

            var sessions = new Mock<ISessionGroup>();
            sessions.Setup(s => s.Broadcast(It.IsAny<IPacket[]>(), It.IsAny<ISessionMatcher>()))
                .Returns((IPacket[] packets, ISessionMatcher matcher) => Task.WhenAll(new[] { _leader, _member, _outsider }
                    .Where(s => matcher.Matches(s.Channel.NotNull().Id)).Select(s => s.SendPacketsAsync(packets))));
            _map.Sessions = sessions.Object;
            _leader.Character.JoinGroup(_team);
            _member.Character.JoinGroup(_team);
        }

        [TestMethod]
        public async Task TheTeamSeesOtherMarksThanTheRestOfTheMap()
        {
            var seen = await TickAsync();

            var (leader, member) = (_leader.Character.CharacterId, _member.Character.CharacterId);
            CollectionAssert.AreEquivalent(new[] { (leader, 831), (member, 830) }, seen[_leader]);
            CollectionAssert.AreEquivalent(new[] { (leader, 831), (member, 830) }, seen[_member]);
            CollectionAssert.AreEquivalent(new[] { (leader, 829), (member, 828) }, seen[_outsider]);
        }

        [TestMethod]
        public async Task TheMarksComeBackEveryFiveSeconds()
        {
            await TickAsync();

            World.Clock.Advance(Duration.FromMilliseconds(4999));
            Assert.AreEqual(0, (await TickAsync())[_member].Length);

            World.Clock.Advance(Duration.FromMilliseconds(1));
            Assert.AreEqual(2, (await TickAsync())[_member].Length);
        }

        [TestMethod]
        public async Task OnceTheRaidHasStartedOnlyTheLeaderIsMarked()
        {
            _team.RaidRun = World.CreateInstanceRun(Mock.Of<IInstanceRunHost>(), Mock.Of<IInstanceScript>(), new Dictionary<int, MapInstance>());

            CollectionAssert.AreEqual(new[] { (_leader.Character.CharacterId, 831) }, (await TickAsync())[_member]);
        }

        [TestMethod]
        public async Task AnOrdinaryGroupShowsNoMark()
        {
            _team.Raid = null;

            Assert.IsTrue((await TickAsync()).Values.All(s => s.Length == 0));
        }

        private async Task<Dictionary<ClientSession, (long, int)[]>> TickAsync()
        {
            var sessions = new[] { _leader, _member, _outsider };
            foreach (var session in sessions)
            {
                session.LastPackets.Clear();
            }

            await _tick.TickAsync(_map, World.Clock.GetCurrentInstant());
            return sessions.ToDictionary(s => s, s => s.LastPackets.OfType<EffectPacket>().Select(p => (p.VisualEntityId, (int)p.Id)).ToArray());
        }
    }
}
