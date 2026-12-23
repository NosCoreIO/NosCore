//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Ticks;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Ecs.Ticks
{
    [TestClass]
    public class SkillResetTickTests
    {
        private TestWorld World;
        private ClientSession Session;
        private SkillResetTick Tick;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Tick = World.Create<SkillResetTick>();
        }

        private Instant Now => World.Clock.GetCurrentInstant();

        [TestMethod]
        public async Task OnlyTheSkillsWhoseCooldownRanOutAreReset()
        {
            Session.Character.PendingResets[5] = Now.Minus(Duration.FromSeconds(1));
            Session.Character.PendingResets[6] = Now.Plus(Duration.FromSeconds(10));

            await Tick.TickAsync(Session.Character.MapInstance, Now);

            CollectionAssert.AreEqual(new long[] { 5 }, Session.LastPackets.OfType<SkillResetPacket>().Select(p => p.CastId).ToArray());
            Assert.IsTrue(Session.Character.PendingResets.ContainsKey(6));
        }

        [TestMethod]
        public async Task EachResetIsSentOnce()
        {
            Session.Character.PendingResets[5] = Now;

            await Tick.TickAsync(Session.Character.MapInstance, Now);
            await Tick.TickAsync(Session.Character.MapInstance, Now);

            Assert.AreEqual(1, Session.LastPackets.OfType<SkillResetPacket>().Count());
        }

        [TestMethod]
        public async Task ASkillIsResetOnceItsTimeComes()
        {
            Session.Character.PendingResets[6] = Now.Plus(Duration.FromSeconds(10));
            await Tick.TickAsync(Session.Character.MapInstance, Now);

            await Tick.TickAsync(Session.Character.MapInstance, Now.Plus(Duration.FromSeconds(10)));

            Assert.AreEqual(6, Session.LastPackets.OfType<SkillResetPacket>().Single().CastId);
        }

        [TestMethod]
        public async Task APlayerLeavingIsNotSentResets()
        {
            Session.Character.PendingResets[5] = Now;
            Session.Character.IsDisconnecting = true;

            await Tick.TickAsync(Session.Character.MapInstance, Now);

            Assert.IsFalse(Session.LastPackets.OfType<SkillResetPacket>().Any());
        }

        [TestMethod]
        public async Task APetsSkillSlotIsResetOnItsOwnersBar()
        {
            var pet = await PetOutAsync();
            pet.Entity.NotNull().PendingResets[1] = Now;

            await Tick.TickAsync(Session.Character.MapInstance, Now);

            Assert.AreEqual(1, Session.LastPackets.OfType<PetsrPacket>().Single().Slot);
            Assert.IsFalse(Session.LastPackets.OfType<SkillResetPacket>().Any(), "a pet's slot is not one of the player's skills");
        }

        [TestMethod]
        public async Task APetWhoseOwnerIsGoneResetsSilently()
        {
            var pet = await PetOutAsync();
            pet.Entity.NotNull().PendingResets[1] = Now;
            World.SessionRegistry.Unregister(Session.ConnectedChannel.Id);

            await Tick.TickAsync(Session.Character.MapInstance, Now);

            Assert.IsFalse(Session.LastPackets.OfType<PetsrPacket>().Any());
            Assert.IsFalse(pet.Entity.NotNull().PendingResets.ContainsKey(1), "the reset is still claimed");
        }

        [TestMethod]
        public async Task APartnersSkillSlotIsResetOnItsOwnersPartnerBar()
        {
            var partner = await MateOutAsync(TestMates.Partner(Session.Character.CharacterId));
            partner.Entity.NotNull().PendingResets[2] = Now;

            await Tick.TickAsync(Session.Character.MapInstance, Now);

            PacketAssert.AreEqual(new PsrPacket { Type = 2 }, Session.LastPackets.OfType<PsrPacket>().Single());
            Assert.IsFalse(Session.LastPackets.OfType<PetsrPacket>().Any(), "a partner's slot is not on the pet's bar");
        }

        private Task<Mate> PetOutAsync() => MateOutAsync(TestMates.Pet(Session.Character.CharacterId));

        private async Task<Mate> MateOutAsync(Mate mate)
        {
            Session.Character.Mates[mate.MateTransportId] = mate;
            await mate.SpawnAsync(Session.Character, Session.Character.MapInstance, 5, 5, World.Create<PartnerSkillCatalog>());
            return mate;
        }
    }
}
