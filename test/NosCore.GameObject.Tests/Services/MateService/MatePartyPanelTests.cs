//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.MapChangeService.Arrival;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.MateService
{
    [TestClass]
    public class MatePartyPanelTests
    {
        private TestWorld World;
        private ClientSession _session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
        }

        [TestMethod]
        public void AloneWithoutAPetThePanelIsEmpty()
        {
            var pinit = _session.Character.GeneratePinit();

            Assert.AreEqual(0, pinit.GroupSize);
            Assert.AreEqual(0, pinit.PinitSubPackets.NotNull().Count, "the recording sends a bare pinit 0 when alone");
        }

        [TestMethod]
        public void AnActivePetIsListedTheWayTheRecordingShows()
        {
            var pet = TestMates.Pet(_session.Character.CharacterId, level: 2);
            _session.Character.Mates[pet.MateTransportId] = pet;

            var pinit = _session.Character.GeneratePinit();

            Assert.AreEqual(1, pinit.GroupSize);
            var entry = pinit.PinitSubPackets.NotNull().Single().NotNull();
            Assert.AreEqual(VisualType.Npc, entry.VisualType);
            Assert.AreEqual(pet.MateTransportId, entry.VisualId);
            Assert.AreEqual(1, entry.GroupPosition);
            Assert.AreEqual(2, entry.Level);
            Assert.AreEqual(-1, entry.Unknown);
            Assert.AreEqual(333, entry.VNum);
        }

        [TestMethod]
        public void PetsAndPartnersKeepTheirOrderWhateverTheirIds()
        {
            const int count = 40;
            foreach (var id in Enumerable.Range(1, count).Reverse())
            {
                var mate = TestMates.Pet(_session.Character.CharacterId);
                mate.MateTransportId = id;
                _session.Character.Mates[id] = mate;
            }

            var listed = _session.Character.GeneratePinit().PinitSubPackets.NotNull().Select(s => (int)s.NotNull().VisualId).ToList();

            CollectionAssert.AreEqual(Enumerable.Range(1, count).ToList(), listed);
        }

        [TestMethod]
        public void APetLeftAtHomeIsNotListed()
        {
            var pet = TestMates.Pet(_session.Character.CharacterId, isTeamMember: false);
            _session.Character.Mates[pet.MateTransportId] = pet;

            Assert.AreEqual(0, _session.Character.GeneratePinit().PinitSubPackets.NotNull().Count);
        }

        [TestMethod]
        public async Task InAGroupThePetComesBeforeThePlayers()
        {
            var other = await World.CreateSessionAsync();
            var group = new Group(GroupType.Group, World.SessionGroupFactory);
            _session.Character.JoinGroup(group);
            other.Character.JoinGroup(group);
            var pet = TestMates.Pet(_session.Character.CharacterId);
            _session.Character.Mates[pet.MateTransportId] = pet;

            var pinit = _session.Character.GeneratePinit();

            Assert.AreEqual(3, pinit.GroupSize);
            CollectionAssert.AreEqual(
                new[] { (VisualType.Npc, 1), (VisualType.Player, 2), (VisualType.Player, 3) },
                pinit.PinitSubPackets.NotNull().Select(s => (s.NotNull().VisualType, s.NotNull().GroupPosition)).ToArray());
        }

        [TestMethod]
        public async Task ARaidTeamIsNotOnThePartyPanel()
        {
            var other = await World.CreateSessionAsync();
            var team = new Group(GroupType.Group, World.SessionGroupFactory) { Raid = new() };
            _session.Character.JoinGroup(team);
            other.Character.JoinGroup(team);
            var pet = TestMates.Pet(_session.Character.CharacterId);
            _session.Character.Mates[pet.MateTransportId] = pet;

            var pinit = _session.Character.GeneratePinit();

            Assert.AreEqual(1, pinit.GroupSize);
            Assert.AreEqual(pet.MateTransportId, pinit.PinitSubPackets.NotNull().Single().NotNull().VisualId);
            Assert.AreEqual(0, team.GeneratePst().Count);
        }

        [TestMethod]
        public async Task TheBarsFollowTheList()
        {
            var other = await World.CreateSessionAsync();
            var group = new Group(GroupType.Group, World.SessionGroupFactory);
            _session.Character.JoinGroup(group);
            other.Character.JoinGroup(group);
            var pet = TestMates.Pet(_session.Character.CharacterId);
            _session.Character.Mates[pet.MateTransportId] = pet;
            _session.LastPackets.Clear();

            await _session.Character.SendPartyPanelAsync();

            var sent = _session.LastPackets.ToList();
            Assert.IsInstanceOfType<PinitPacket>(sent.First());
            CollectionAssert.AreEqual(new[] { other.Character.VisualId, pet.MateTransportId },
                sent.Skip(1).Cast<PstPacket>().Select(bar => bar.VisualId).ToArray());
        }

        // Arriving on a map sends the bars at their own place in a longer burst.
        [TestMethod]
        public void NobodySendsTheListWithoutTheBars()
        {
            const BindingFlags declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static
                | BindingFlags.DeclaredOnly;
            var senders = typeof(GroupPackets).Assembly.GetTypes()
                .Where(type => type.GetMethods(declared).SelectMany(MethodCalls.In)
                    .Any(called => called.DeclaringType == typeof(GroupPackets) && called.Name == nameof(GroupPackets.GeneratePinit)))
                .Select(type => type.DeclaringType ?? type).Distinct();

            CollectionAssert.AreEquivalent(new[] { typeof(GroupPackets), typeof(PanelArrivalStep) }, senders.ToList());
        }
    }
}
