//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.StaticEntities;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Guri;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.ClientPackets.Mates;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using Item = NosCore.GameObject.Services.ItemGenerationService.Item.Item;

namespace NosCore.GameObject.Tests.Services.MateService
{
    [TestClass]
    public class PartnerSpecialistTransformTests
    {
        private TestWorld World;
        private const short PartnerSpecialist = 900;
        private const short PlayerSpecialist = 901;
        private const short SpecialistMorph = 2041;
        private const byte SkillSet = 9;

        private ClientSession _session;
        private ItemGenerationService _items;
        private PartnerSpecialistService _specialists;
        private PartnerEquipmentService _equipment;
        private Mate _partner;
        private BuffService _buffs;
        private Mock<ISessionGroup> _onlookers;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(0);
            _onlookers = new Mock<ISessionGroup>();
            _session.Character.MapInstance.Sessions = _onlookers.Object;
            _items = World.CreateItemGenerator(new List<ItemDto>
            {
                new Item
                {
                    Type = NoscorePocketType.Equipment, VNum = PartnerSpecialist, ItemType = ItemType.Specialist,
                    EquipmentSlot = EquipmentType.Sp, ItemSubType = 4, Morph = SpecialistMorph,
                    PartnerSkillSet = SkillSet, PartnerSpecialistName = Game18NConstString.Foxy, Speed = 3
                },
                new Item
                {
                    Type = NoscorePocketType.Equipment, VNum = PlayerSpecialist, ItemType = ItemType.Specialist,
                    EquipmentSlot = EquipmentType.Sp, ItemSubType = 0, Morph = 1
                }
            });
            World.Inject(new List<SkillDto>
            {
                new() { SkillVNum = 1317, CastId = 2, SkillType = 5, UpgradeType = SkillSet },
                new() { SkillVNum = 1315, CastId = 0, SkillType = 5, UpgradeType = SkillSet },
                new() { SkillVNum = 1316, CastId = 1, SkillType = 5, UpgradeType = SkillSet },
                new() { SkillVNum = 1318, CastId = 0, SkillType = 5, UpgradeType = SkillSet + 1 },
                new() { SkillVNum = 1000, CastId = 0, SkillType = 1, UpgradeType = SkillSet }
            });
            World.UseRealHandlersOf<MovementConditionChangedEvent>();
            _buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(_buffs);
            _specialists = World.Create<PartnerSpecialistService>();
            _equipment = new PartnerEquipmentService(World.InventoryMoves, _specialists, World.Create<PartnerSkillCatalog>(), World.Clock, World.Create<ICardCatalog>());
        }

        [TestMethod]
        public async Task APartnerSpecialistCardCanBeWornByAPartner()
        {
            await new Spec("A partner specialist card dropped on a partner goes into its specialist slot and shows in sc_n")
                .GivenAsync(APartnerIsOut)
                .WhenAsync(TheOwnerDrops_OnThePartner, PartnerSpecialist)
                .Then(ThePartnerShouldWear_, PartnerSpecialist)
                .And(ScnShouldListTheSpecialist_, PartnerSpecialist)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayersSpecialistCardIsRefused()
        {
            await new Spec("A player's specialist card is refused on a partner")
                .GivenAsync(APartnerIsOut)
                .WhenAsync(TheOwnerDrops_OnThePartner, PlayerSpecialist)
                .Then(ThePartnerShouldWearNoSpecialist)
                .And(TheOwnerShouldBeTold_, Game18NConstString.PartnerCanNotUseThatEquipment)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePartnerButtonStartsTheTransformationBar()
        {
            await new Spec("Calling up a partner's specialist starts a five-second bar, and the partner dances once the client draws it")
                .GivenAsync(APartnerIsOut)
                .AndAsync(TheOwnerDrops_OnThePartner, PartnerSpecialist)
                .WhenAsync(TheOwnerCallsUpTheSpecialist)
                .AndAsync(TheClientDrawsThePartnersBar)
                .Then(AFiveSecondBarEndingInPsl1ShouldStart)
                .And(ThePartnerShouldDance)
                .And(ThePartnerShouldNotBeTransformed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePartnerTransformsWhenTheBarRunsOut()
        {
            await new Spec("Once the bar has run, psl 1 transforms the partner into its specialist with its effect and animation")
                .GivenAsync(APartnerIsOut)
                .AndAsync(TheOwnerDrops_OnThePartner, PartnerSpecialist)
                .AndAsync(TheOwnerCallsUpTheSpecialist)
                .And(_MillisecondsPass, 5000)
                .WhenAsync(TheBarHasRun)
                .Then(ThePartnerShouldLookLike_, SpecialistMorph)
                .And(TheTransformationEffectAndAnimationShouldPlay)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheOwnerGetsThePartnersLinesInTheGamesOrder()
        {
            await new Spec("psl 1 sends the owner cond, sc_n, pski, then a pinit drawing the partner with its card's look")
                .GivenAsync(APartnerIsOut)
                .AndAsync(TheOwnerDrops_OnThePartner, PartnerSpecialist)
                .AndAsync(TheOwnerCallsUpTheSpecialist)
                .And(_MillisecondsPass, 5000)
                .And(TheOwnersEarlierPacketsAreSetAside)
                .WhenAsync(TheBarHasRun)
                .Then(TheOwnerShouldGetCondScnPskiPinitInOrder)
                .And(ThePartyPanelShouldDrawThePartnerAs_, SpecialistMorph)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATransformedPartnerShowsItsCardsName()
        {
            await new Spec("A transformed partner carries its card's name as its title, for onlookers, in sc_n and in the party panel")
                .GivenAsync(APartnerIsOut)
                .AndAsync(TheOwnerDrops_OnThePartner, PartnerSpecialist)
                .AndAsync(TheOwnerCallsUpTheSpecialist)
                .And(_MillisecondsPass, 5000)
                .WhenAsync(TheBarHasRun)
                .Then(ThePartnerShouldBeNamed_, Game18NConstString.Foxy)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TurningBackDropsTheCardsName()
        {
            await new Spec("A partner turned back no longer carries its card's name")
                .GivenAsync(APartnerIsOut)
                .AndAsync(TheOwnerDrops_OnThePartner, PartnerSpecialist)
                .AndAsync(ThePartnerIsTransformed)
                .WhenAsync(TheOwnerCallsUpTheSpecialist)
                .Then(ThePartnerShouldBeNamed_, (Game18NConstString)0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATransformedPartnerGetsItsCardsSkillBar()
        {
            await new Spec("Transforming fills the partner skill bar with its card's three skills in slot order")
                .GivenAsync(APartnerIsOut)
                .AndAsync(TheOwnerDrops_OnThePartner, PartnerSpecialist)
                .AndAsync(TheOwnerCallsUpTheSpecialist)
                .And(_MillisecondsPass, 5000)
                .WhenAsync(TheBarHasRun)
                .Then(TheSkillBarShouldHold_, new short[] { 1315, 1316, 1317 })
                .And(TheOnlookersShouldSeeTheSkills_, new short[] { 1315, 1316, 1317 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillNotLearnedYetStaysOffTheSkillBar()
        {
            await new Spec("A skill of the card the partner has not learned yet is left off its skill bar and shown empty to everyone")
                .GivenAsync(APartnerIsOut)
                .AndAsync(TheOwnerDrops_OnThePartner, PartnerSpecialist)
                .And(TheSkillInSlot_IsNotLearned, 2)
                .AndAsync(TheOwnerCallsUpTheSpecialist)
                .And(_MillisecondsPass, 5000)
                .WhenAsync(TheBarHasRun)
                .Then(TheSkillBarShouldHoldOnly_AndTheWindowAnEmptyThirdSlot, new short[] { 1315, 1316 })
                .And(TheOnlookersShouldSeeTheSkills_, new short[] { 1315, 1316, 0 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATransformedPartnerComesBackWithItsSkills()
        {
            await new Spec("A transformed partner that leaves the map and comes back, as after its owner's revival, shows its skills again")
                .GivenAsync(APartnerIsOut)
                .AndAsync(TheOwnerDrops_OnThePartner, PartnerSpecialist)
                .AndAsync(TheOwnerCallsUpTheSpecialist)
                .And(_MillisecondsPass, 5000)
                .AndAsync(TheBarHasRun)
                .And(TheOwnersEarlierPacketsAreSetAside)
                .WhenAsync(ThePartnerLeavesAndComesBack)
                .Then(TheOwnersSkillBarShouldHold_, new short[] { 1315, 1316, 1317 })
                .And(TheOnlookersShouldSeeTheSkills_, new short[] { 1315, 1316, 1317 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TurningBackClearsTheSkillBar()
        {
            await new Spec("Turning a transformed partner back takes its skill bar away")
                .GivenAsync(APartnerIsOut)
                .AndAsync(TheOwnerDrops_OnThePartner, PartnerSpecialist)
                .AndAsync(ThePartnerIsTransformed)
                .WhenAsync(TheOwnerCallsUpTheSpecialist)
                .Then(TheSkillBarShouldBeCleared)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task Psl1WithoutAFinishedBarIsIgnored()
        {
            await new Spec("Finishing before the bar has run its length does not transform the partner")
                .GivenAsync(APartnerIsOut)
                .AndAsync(TheOwnerDrops_OnThePartner, PartnerSpecialist)
                .AndAsync(TheOwnerCallsUpTheSpecialist)
                .And(_MillisecondsPass, 1000)
                .WhenAsync(TheBarHasRun)
                .Then(ThePartnerShouldNotBeTransformed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePartnerButtonTurnsATransformedPartnerBack()
        {
            await new Spec("Calling up a transformed partner turns it back and starts a 10 second cooldown")
                .GivenAsync(APartnerIsOut)
                .AndAsync(TheOwnerDrops_OnThePartner, PartnerSpecialist)
                .AndAsync(ThePartnerIsTransformed)
                .WhenAsync(TheOwnerCallsUpTheSpecialist)
                .Then(ThePartnerShouldLookLike_, (short)-1)
                .And(TheCooldownShouldBeShownFor_Seconds, 10)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TransformingDropsTheCardsThePartnerHolds()
        {
            await new Spec("A partner that transforms loses the cards it holds")
                .GivenAsync(APartnerIsOut)
                .AndAsync(TheOwnerDrops_OnThePartner, PartnerSpecialist)
                .AndAsync(ThePartnerHoldsACard)
                .WhenAsync(ThePartnerIsTransformed)
                .Then(ThePartnerShouldHoldNoCard)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TurningBackDropsTheCardsThePartnerHolds()
        {
            await new Spec("A partner that turns back loses the cards it holds")
                .GivenAsync(APartnerIsOut)
                .AndAsync(TheOwnerDrops_OnThePartner, PartnerSpecialist)
                .AndAsync(ThePartnerIsTransformed)
                .AndAsync(ThePartnerHoldsACard)
                .WhenAsync(TheOwnerCallsUpTheSpecialist)
                .Then(ThePartnerShouldHoldNoCard)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePartnerCannotTransformDuringTheCooldown()
        {
            await new Spec("Within the cooldown psl 0 shows the seconds left and starts no bar")
                .GivenAsync(APartnerIsOut)
                .AndAsync(TheOwnerDrops_OnThePartner, PartnerSpecialist)
                .AndAsync(ThePartnerIsTransformed)
                .AndAsync(TheOwnerCallsUpTheSpecialist)
                .And(_MillisecondsPass, 4000)
                .WhenAsync(TheOwnerCallsUpTheSpecialist)
                .Then(TheOwnerShouldBeTold_, Game18NConstString.CantTrasformWithSideEffect)
                .And(TheRefusalIsAlsoInTheChatInRed)
                .And(NoBarShouldStart)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePartnerCanTransformAgainAfterTheCooldown()
        {
            await new Spec("Once the 10 seconds have passed psl 0 starts the bar again")
                .GivenAsync(APartnerIsOut)
                .AndAsync(TheOwnerDrops_OnThePartner, PartnerSpecialist)
                .AndAsync(ThePartnerIsTransformed)
                .AndAsync(TheOwnerCallsUpTheSpecialist)
                .And(_MillisecondsPass, 10000)
                .WhenAsync(TheOwnerCallsUpTheSpecialist)
                .Then(AFiveSecondBarEndingInPsl1ShouldStart)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APartnerWithoutASpecialistCardCannotTransform()
        {
            await new Spec("Calling up a partner without a specialist card says none is equipped")
                .GivenAsync(APartnerIsOut)
                .WhenAsync(TheOwnerCallsUpTheSpecialist)
                .Then(TheOwnerShouldBeTold_, Game18NConstString.EquipPartnerWithSpecialist)
                .And(TheRefusalIsAlsoInTheChatInRed)
                .And(NoBarShouldStart)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMountedOwnerCannotCallUpThePartnersSpecialist()
        {
            await new Spec("An owner on a mount cannot call up the partner's specialist")
                .GivenAsync(APartnerIsOut)
                .AndAsync(TheOwnerDrops_OnThePartner, PartnerSpecialist)
                .And(TheOwnerIsMounted)
                .WhenAsync(TheOwnerCallsUpTheSpecialist)
                .Then(NoBarShouldStart)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOwnerWithoutAPartnerOutGetsNoBar()
        {
            await new Spec("Calling up a specialist with no partner in the team says the partner has to come along")
                .WhenAsync(TheOwnerCallsUpTheSpecialist)
                .Then(NoBarShouldStart)
                .And(TheOwnerShouldBeTold_, Game18NConstString.PartnerMustAccompanying)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TakingTheCardOffTurnsThePartnerBack()
        {
            await new Spec("Taking the card off a transformed partner turns it back")
                .GivenAsync(APartnerIsOut)
                .AndAsync(TheOwnerDrops_OnThePartner, PartnerSpecialist)
                .AndAsync(ThePartnerIsTransformed)
                .WhenAsync(TheOwnerTakesTheCardOff)
                .Then(ThePartnerShouldLookLike_, (short)-1)
                .And(ThePartnerShouldWearNoSpecialist)
                .ExecuteAsync();
        }

        private async Task APartnerIsOut()
        {
            _partner = TestMates.Partner(_session.Character.CharacterId);
            _session.Character.Mates[_partner.MateTransportId] = _partner;
            await _partner.SpawnAsync(_session.Character, _session.Character.MapInstance, 5, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
        }

        private Task TheOwnerDrops_OnThePartner(short vnum)
        {
            var item = _items.Create(vnum, 1);
            if (item is SpecialistInstance card)
            {
                foreach (var slot in Enumerable.Range(0, 3))
                {
                    card.SetPartnerSkillRank(slot, SpPartnerRank.F);
                }
            }

            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(item, _session.Character.CharacterId),
                NoscorePocketType.Equipment, 0);
            return _equipment.WearAsync(_session.Character, NoscorePocketType.Equipment, 0, 1);
        }

        private void TheSkillInSlot_IsNotLearned(int slot) =>
            _partner.Specialist(_session.Character.Inventory).NotNull().SetPartnerSkillRank(slot, SpPartnerRank.NotIdentifiedYet);

        private void TheSkillBarShouldHoldOnly_AndTheWindowAnEmptyThirdSlot(short[] skills)
        {
            var bar = _session.LastPackets.OfType<PSkiPacket>().Single();
            CollectionAssert.AreEqual(skills, new[] { (short)bar.FirstSkill, (short?)bar.SecondSkill });
            Assert.IsNull(bar.ThirdSkill);
            var third = _session.LastPackets.OfType<ScnPacket>().Last().Skill3Details.NotNull();
            Assert.AreEqual((0L, SpPartnerRank.NotIdentifiedYet), (third.SkillId, third.Rank));
        }

        private Task TheOwnerTakesTheCardOff() => _equipment.RemoveAsync(_session.Character, EquipmentType.Sp, 1);

        private async Task ThePartnerIsTransformed()
        {
            await TheOwnerCallsUpTheSpecialist();
            _MillisecondsPass(5000);
            await TheBarHasRun();
            _session.LastPackets.Clear();
            _onlookers.Invocations.Clear();
        }

        private Task ThePartnerHoldsACard() => _buffs.ApplyAsync(_partner.Entity.NotNull(),
            new CardDto { CardId = 72, Duration = 3000 }, [], null);

        private void ThePartnerShouldHoldNoCard() => Assert.IsEmpty(_buffs.GetActiveBuffs(_partner.Entity.NotNull()));

        private void TheOwnerIsMounted() => _session.Character.Mount();

        private Task TheOwnerCallsUpTheSpecialist() => _specialists.ToggleAsync(_session.Character);

        private Task TheBarHasRun() => _specialists.TransformAsync(_session.Character);

        private Task TheClientDrawsThePartnersBar() =>
            World.Create<DelayBarHandler>().HandleRoutedAsync(new GuriPacketReceivedEvent(_session,
                new NosCore.Packets.ClientPackets.UI.GuriPacket { Type = GuriPacketType.CharacterAnimation }));

        private IEnumerable<IPacket> Broadcast() =>
            _onlookers.Invocations.SelectMany(i => i.Arguments)
                .SelectMany(a => a is IEnumerable<IPacket> many ? many : a is IPacket one ? new[] { one } : []);

        private void _MillisecondsPass(int milliseconds) =>
            World.Clock.Advance(Duration.FromMilliseconds(milliseconds));

        private void ThePartnerShouldWear_(short vnum) =>
            Assert.AreEqual(vnum, _partner.Specialist(_session.Character.Inventory)?.ItemVNum);

        private void ThePartnerShouldWearNoSpecialist() =>
            Assert.IsNull(_session.Character.Inventory.LoadBySlotAndType(EquipmentType.Sp,
                NoscorePocketType.FirstPartnerInventory));

        private void ScnShouldListTheSpecialist_(short vnum) =>
            Assert.AreEqual(vnum, _session.LastPackets.OfType<ScnPacket>().Last().SpDetails?.ItemId);

        private void TheRefusalIsAlsoInTheChatInRed() =>
            Assert.AreEqual(_session.LastPackets.OfType<MsgiPacket>().Last().Message,
                _session.LastPackets.OfType<SayiPacket>().Single(p => p.Type == SayColorType.Red
                    && p.Message != Game18NConstString.DurationOfSideEffect).Message);

        private void TheOwnerShouldBeTold_(Game18NConstString message) =>
            Assert.IsTrue(_session.LastPackets.OfType<MsgiPacket>().Any(s => s.Message == message)
                || _session.LastPackets.OfType<SayiPacket>().Any(s => s.Message == message));

        private void AFiveSecondBarEndingInPsl1ShouldStart()
        {
            var delay = _session.LastPackets.OfType<PdelayPacket>().Single();
            Assert.AreEqual(5000, delay.Delay);
            Assert.AreEqual(DelayPacketType.Locomotion, delay.Type);
            Assert.AreEqual(PslPacketType.Wear, ((PslPacket)delay.Packet.NotNull()).Type);
        }

        private void NoBarShouldStart() => Assert.IsFalse(_session.LastPackets.OfType<PdelayPacket>().Any());

        private void ThePartnerShouldDance() =>
            Assert.IsTrue(Broadcast().OfType<GuriDancePacket>()
                .Any(s => s.VisualType == VisualType.Npc && s.VisualId == _partner.MateTransportId));

        private void ThePartnerShouldNotBeTransformed()
        {
            Assert.IsNull(_partner.SpecialistMorph);
            Assert.IsFalse(Broadcast().OfType<CModePacket>().Any());
        }

        private void ThePartnerShouldLookLike_(short morph)
        {
            var cMode = Broadcast().OfType<CModePacket>().Last();
            Assert.AreEqual(_partner.MateTransportId, cMode.VisualId);
            Assert.AreEqual(morph, cMode.Morph);
            Assert.IsNull(cMode.MorphBonus);
            Assert.IsNull(cMode.Size);
            Assert.IsNull(cMode.MorphSkin);
            Assert.AreEqual(morph, Broadcast().OfType<InPacket>().Last().InNonPlayerSubPacket.NotNull().Morph);
            Assert.AreEqual(morph, _session.LastPackets.OfType<ScnPacket>().Last().MorphId);
        }

        private void TheOwnersEarlierPacketsAreSetAside() => _session.LastPackets.Clear();

        private void TheOwnerShouldGetCondScnPskiPinitInOrder()
        {
            var expected = new[] { typeof(CondPacket), typeof(ScnPacket), typeof(PSkiPacket), typeof(PinitPacket) };
            CollectionAssert.AreEqual(expected,
                _session.LastPackets.Select(p => p.NotNull().GetType()).Where(expected.Contains).ToArray());
        }

        private void ThePartyPanelShouldDrawThePartnerAs_(short morph)
        {
            var entry = _session.LastPackets.OfType<PinitPacket>().Single().PinitSubPackets.NotNull()
                .Single(s => s.NotNull().VisualId == _partner.MateTransportId).NotNull();
            Assert.AreEqual(VisualType.Npc, entry.VisualType);
            Assert.AreEqual(morph, entry.VNum);
        }

        private void ThePartnerShouldBeNamed_(Game18NConstString name)
        {
            Assert.AreEqual(name, Broadcast().OfType<InPacket>().Last().InNonPlayerSubPacket.NotNull().Title);
            Assert.AreEqual(name, _session.LastPackets.OfType<ScnPacket>().Last().SpecialistName);
            var entry = _session.LastPackets.OfType<PinitPacket>().Last().PinitSubPackets.NotNull()
                .Single(s => s.NotNull().VisualId == _partner.MateTransportId).NotNull();
            Assert.AreEqual((short)name, entry.Race);
        }

        private void TheSkillBarShouldHold_(short[] skills)
        {
            var bar = _session.LastPackets.OfType<PSkiPacket>().Single();
            CollectionAssert.AreEqual(skills, new short?[] { (short)bar.FirstSkill, (short?)bar.SecondSkill, (short?)bar.ThirdSkill });
            var scn = _session.LastPackets.OfType<ScnPacket>().Last();
            CollectionAssert.AreEqual(skills, new[] { scn.Skill1Details, scn.Skill2Details, scn.Skill3Details }
                .Select(s => (short)s.NotNull().SkillId).ToArray());
        }

        private async Task ThePartnerLeavesAndComesBack()
        {
            await _partner.DespawnAsync(_session.Character.MapInstance);
            await _partner.SpawnAsync(_session.Character, _session.Character.MapInstance, 5, 5, World.Create<PartnerSkillCatalog>());
        }

        private void TheOwnersSkillBarShouldHold_(short[] skills)
        {
            var bar = _session.LastPackets.OfType<PSkiPacket>().Single();
            CollectionAssert.AreEqual(skills, new short?[] { (short)bar.FirstSkill, (short?)bar.SecondSkill, (short?)bar.ThirdSkill });
        }

        private void TheOnlookersShouldSeeTheSkills_(short[] skills)
        {
            var sub = Broadcast().OfType<InPacket>().Last().InNonPlayerSubPacket.NotNull();
            CollectionAssert.AreEqual(skills, new[] { sub.Skill1, sub.Skill2, sub.Skill3 });
        }

        private void TheSkillBarShouldBeCleared()
        {
            Assert.AreEqual(0, _session.LastPackets.OfType<DpskiPacket>().Single().State);
            Assert.IsFalse(_session.LastPackets.OfType<PSkiPacket>().Any());
        }

        private void TheTransformationEffectAndAnimationShouldPlay()
        {
            var broadcast = Broadcast().ToList();
            var effect = broadcast.FindIndex(p => p is EffectPacket s && s.VisualEntityId == _partner.MateTransportId && s.Id == 196);
            Assert.AreNotEqual(-1, effect);
            PacketAssert.AreEqual(new GuriPacket
            {
                Type = GuriPacketType.CharacterAnimation,
                Argument = (uint)VisualType.Npc,
                EntityId = _partner.MateTransportId,
                Value = 10,
                SecondValue = 0
            }, broadcast.ElementAtOrDefault(effect + 1) as GuriPacket);
        }

        private void TheCooldownShouldBeShownFor_Seconds(int seconds)
        {
            Assert.AreEqual(seconds, _session.LastPackets.OfType<PsdPacket>().Single().SpCooldown);
            Assert.AreEqual(Game18NConstString.DurationOfSideEffect, _session.LastPackets.OfType<SayiPacket>().Last().Message);
        }
    }
}
