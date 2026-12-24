//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.DignityService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Mates
{
    [TestClass]
    public class MatesLeaveUndignifiedOwnerTests
    {
        private TestWorld World;
        private ClientSession _session;
        private Mate _pet;
        private Mate _partner;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            World.UseRealHandlersOf<DignityTierLostEvent>();
            _pet = await OutAsync(TestMates.Pet(_session.Character.CharacterId), 5);
            _partner = await OutAsync(TestMates.Partner(_session.Character.CharacterId), 6);
            _session.LastPackets.Clear();
        }

        [TestMethod]
        public async Task DroppingToTheLowestTierSendsTheMatesHome()
        {
            await new Spec("Losing enough dignity to reach the lowest tier sends the pet and the partner back to the Miniland")
                .Given(ThePlayersDignityIs_, (short)-790)
                .WhenAsync(Losing_Dignity, (short)20)
                .Then(TheMatesShouldBeOut_, false)
                .And(ThePlayerShouldBeToldOfTheirDignity_Times, 1)
                .And(ThePartyPanelShouldListNobody)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DroppingToAHigherTierKeepsThem()
        {
            await new Spec("A tier above the lowest one keeps the mates out")
                .Given(ThePlayersDignityIs_, (short)-590)
                .WhenAsync(Losing_Dignity, (short)20)
                .Then(TheMatesShouldBeOut_, true)
                .And(ThePlayerShouldBeToldOfTheirDignity_Times, 0)
                .ExecuteAsync();
        }

        private async Task<Mate> OutAsync(Mate mate, short x)
        {
            _session.Character.Mates[mate.MateTransportId] = mate;
            await mate.SpawnAsync(_session.Character, _session.Character.MapInstance, x, 5, World.Create<PartnerSkillCatalog>());
            return mate;
        }

        private void ThePlayersDignityIs_(short dignity) => _session.Character.Dignity = dignity;

        private Task Losing_Dignity(short amount) =>
            _session.Character.LoseDignityAsync(new DignityService(), World.Create<IGameEventDispatcher>(), amount);

        private void TheMatesShouldBeOut_(bool expected)
        {
            foreach (var mate in new[] { _pet, _partner })
            {
                Assert.AreEqual(expected, mate.IsTeamMember);
                Assert.AreEqual(expected, mate.Entity != null);
            }
        }

        private void ThePlayerShouldBeToldOfTheirDignity_Times(int times) =>
            Assert.AreEqual(times, _session.LastPackets.OfType<MsgiPacket>()
                .Count(p => p.Message == Game18NConstString.DignityTooLawForNosmate));

        private void ThePartyPanelShouldListNobody() =>
            Assert.AreEqual(0, _session.LastPackets.OfType<PinitPacket>().Last().PinitSubPackets?.Count ?? 0);
    }
}
