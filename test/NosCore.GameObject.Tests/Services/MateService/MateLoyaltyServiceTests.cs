//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.ServerPackets.Chats;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.MateService
{
    [TestClass]
    public class MateLoyaltyServiceTests
    {
        private TestWorld World;
        private ClientSession _session;
        private GameObject.Services.MateService.Mate _pet;
        private Mock<IMinilandRegistry> _minilands;
        private MateLoyaltyService _service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _pet = TestMates.Pet(_session.Character.CharacterId);
            _session.Character.Mates[_pet.MateTransportId] = _pet;
            _minilands = World.Freeze<Mock<IMinilandRegistry>>();
            _service = World.Create<MateLoyaltyService>();
            _session.LastPackets.Clear();
        }

        [TestMethod]
        public async Task AFightCostsOneLoyaltyEveryTenSeconds()
        {
            await new Spec("A pet loses one loyalty every ten seconds of a fight")
                .Given(ThePetHas_Loyalty, (short)1000)
                .AndAsync(ThePetIsOut)
                .And(ThePetIsHit)
                .WhenAsync(TheMapTicksAsync)
                .AndAsync(TheMapTicksAfter_SecondsAsync, 9)
                .Then(ThePetShouldHave_Loyalty, (short)999)
                .And(TheOwnerSeesTheLoyalty_, (short)999)
                .WhenAsync(TheMapTicksAfter_SecondsAsync, 1)
                .Then(ThePetShouldHave_Loyalty, (short)998)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePetKeepsItsLoyaltyOnceTheFightIsOver()
        {
            await new Spec("Fifteen seconds after its last blow a pet stops losing loyalty")
                .Given(ThePetHas_Loyalty, (short)1000)
                .AndAsync(ThePetIsOut)
                .And(ThePetIsHit)
                .WhenAsync(TheMapTicksAfter_SecondsAsync, 16)
                .Then(ThePetShouldHave_Loyalty, (short)1000)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyThePetsOwnFightCounts()
        {
            await new Spec("An owner who fights alone does not cost the pet loyalty")
                .Given(ThePetHas_Loyalty, (short)1000)
                .AndAsync(ThePetIsOut)
                .And(TheOwnerAttacks)
                .WhenAsync(TheMapTicksAsync)
                .Then(ThePetShouldHave_Loyalty, (short)1000)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APetLowOnLoyaltyLooksUnhappy()
        {
            await new Spec("Below 100 loyalty a pet shows it is unhappy instead of its pick-up sparkle")
                .Given(ThePetPicksUpItems)
                .And(ThePetHas_Loyalty, (short)100)
                .AndAsync(ThePetIsOut)
                .Then(TheSignOverThePetShouldBe_, MateExtensions.PickUpAuraEffect)
                .Given(ThePetIsHit)
                .WhenAsync(TheMapTicksAsync)
                .Then(TheSignOverThePetShouldBe_, UnhappySign)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneElsesMinilandWinsLoyaltyBackToo()
        {
            await new Spec("A visitor's pets win back loyalty as well")
                .Given(ThePetHas_Loyalty, (short)0)
                .And(TheOwnerVisitsAMiniland)
                .WhenAsync(TheMapTicksAsync)
                .Then(ThePetShouldHave_Loyalty, (short)100)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APartnerLosesNoLoyalty()
        {
            await new Spec("Neither a fight nor a knock-out costs a partner loyalty")
                .Given(TheMateIsAPartner)
                .And(ThePetHas_Loyalty, (short)1000)
                .AndAsync(ThePetIsOut)
                .And(ThePetIsHit)
                .WhenAsync(TheMapTicksAsync)
                .AndAsync(ThePetIsKnockedOutAsync)
                .Then(ThePetShouldHave_Loyalty, (short)1000)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AKnockOutEmptiesLowLoyaltyAndWarnsTheOwner()
        {
            await new Spec("A knock-out costs 50 loyalty, stops at 0 and tells the owner to feed the pet")
                .Given(ThePetHas_Loyalty, (short)30)
                .WhenAsync(ThePetIsKnockedOutAsync)
                .Then(ThePetShouldHave_Loyalty, (short)0)
                .And(TheOwnerWasTold_, Game18NConstString.PetLoyaltyIsEmpty)
                .And(TheChatSaysInRed_, Game18NConstString.PetLoyaltyIsEmpty)
                .And(TheChatSaysInRed_, Game18NConstString.FeedPetOrGoToMiniland)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheOwnersMinilandWinsLoyaltyBack()
        {
            await new Spec("While the owner is in their own Miniland, pets win back 100 loyalty every 10 seconds")
                .Given(ThePetHas_Loyalty, (short)0)
                .And(TheOwnerStandsInTheirMiniland)
                .WhenAsync(TheMapTicksAsync)
                .AndAsync(TheMapTicksAsync)
                .Then(ThePetShouldHave_Loyalty, (short)100)
                .WhenAsync(TheMapTicksAfter_SecondsAsync, 10)
                .Then(ThePetShouldHave_Loyalty, (short)200)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OtherMapsWinNothingBack()
        {
            await new Spec("Away from the owner's Miniland loyalty does not come back")
                .Given(ThePetHas_Loyalty, (short)0)
                .WhenAsync(TheMapTicksAsync)
                .Then(ThePetShouldHave_Loyalty, (short)0)
                .ExecuteAsync();
        }

        private void ThePetHas_Loyalty(short loyalty) => _pet.Loyalty = loyalty;

        private const short UnhappySign = 5003;

        private void ThePetPicksUpItems() => _pet.CanPickUp = true;

        private void TheSignOverThePetShouldBe_(short effect) => Assert.AreEqual(effect, _pet.Entity.NotNull().Effect);

        private void TheOwnerVisitsAMiniland()
        {
            var mapInstanceId = _session.Character.MapInstanceId;
            _minilands.Setup(m => m.GetByMapInstanceId(mapInstanceId))
                .Returns(new Miniland { OwnerId = _session.Character.CharacterId + 1, MapInstanceId = mapInstanceId });
        }

        private Task ThePetIsOut() =>
            _pet.SpawnAsync(_session.Character, _session.Character.MapInstance, 1, 1, World.Create<PartnerSkillCatalog>());

        private void TheMateIsAPartner()
        {
            _session.Character.Mates.Clear();
            _pet = TestMates.Partner(_session.Character.CharacterId);
            _session.Character.Mates[_pet.MateTransportId] = _pet;
        }

        private void TheOwnerAttacks() => _session.Character.LastAttack = World.Clock.GetCurrentInstant();

        private void ThePetIsHit() => _pet.Entity.NotNull().LastDamaged = World.Clock.GetCurrentInstant();

        private void TheOwnerStandsInTheirMiniland()
        {
            var mapInstanceId = _session.Character.MapInstanceId;
            _minilands.Setup(m => m.GetByMapInstanceId(mapInstanceId))
                .Returns(new Miniland { OwnerId = _session.Character.CharacterId, MapInstanceId = mapInstanceId });
        }

        private Task ThePetIsKnockedOutAsync() => _service.KnockedOutAsync(_session.Character, _pet);

        private Task TheMapTicksAsync() => _service.TickAsync(_session.Character.MapInstance);

        private Task TheMapTicksAfter_SecondsAsync(int seconds)
        {
            World.Clock.AdvanceSeconds(seconds);
            return _service.TickAsync(_session.Character.MapInstance);
        }

        private void ThePetShouldHave_Loyalty(short loyalty) => Assert.AreEqual(loyalty, _pet.Loyalty);

        private void TheOwnerSeesTheLoyalty_(short loyalty) =>
            Assert.AreEqual(loyalty, _session.LastPackets.OfType<ScpPacket>().Last().Loyalty);

        private void TheChatSaysInRed_(Game18NConstString message) =>
            Assert.IsTrue(_session.LastPackets.OfType<SayiPacket>().Any(p => p.Type == SayColorType.Red && p.Message == message));

        private void TheOwnerWasTold_(Game18NConstString message) =>
            Assert.IsTrue(_session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == message));
    }
}
