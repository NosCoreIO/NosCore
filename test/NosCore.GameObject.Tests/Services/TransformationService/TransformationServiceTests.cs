//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Messaging;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Algorithm.SpeedService;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.ExperienceService;
using NosCore.Algorithm.HeroExperienceService;
using NosCore.Algorithm.JobExperienceService;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Specialists;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.GameObject.Services.SkillService;
using NosCore.Shared.Enumerations;
using System;
using System.Linq;
using System.Threading;
using NosCore.GameObject.Services.TransformationService;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using SpecLight;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.TransformationService
{
    [TestClass]
    public class TransformationServiceTests
    {
        private TestWorld World;
        private static readonly ILogger<NosCore.GameObject.Services.TransformationService.TransformationService> Logger = new Mock<ILogger<NosCore.GameObject.Services.TransformationService.TransformationService>>().Object;
        private ITransformationService Service;
        private NosCore.GameObject.Services.BattleService.BuffService Buffs;
        private Mock<NosCore.GameObject.Services.BattleService.IVitalityService> Vitality = new();
        private ClientSession Session;
        private Mock<ISessionGroup> Onlookers = new();
        private Mock<GameObject.Services.SkillService.ISkillService> SkillBar = new();
        private const short BoostCardId = 336;
        private const short MountWithABuff = 13752;
        private const short RidingCardId = 4328;
        private const short BoostedRidingCardId = 4329;
        private const short LowLevelCardId = 684;
        private Mock<NosCore.GameObject.Services.BattleService.ICardCatalog> Cards;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Session.Character.MapInstance = World.GetBaseMap(1);

            var cards = World.Freeze<Mock<NosCore.GameObject.Services.BattleService.ICardCatalog>>();
            Cards = cards;
            Buffs = World.Create<NosCore.GameObject.Services.BattleService.BuffService>();
            World.Inject<NosCore.GameObject.Services.BattleService.IBuffService>(Buffs);
            cards.Setup(c => c.IsGrantedBy(BoostCardId, NosCore.Data.Enumerations.Items.ItemEffectType.SpeedBooster)).Returns(true);
            var ridingCard = new NosCore.Data.StaticEntities.CardDto { CardId = RidingCardId, GroupId = RidingCardId, Duration = 30000 };
            cards.Setup(c => c.GetItemCard(MountWithABuff)).Returns(ridingCard);
            cards.Setup(c => c.GetCard(RidingCardId)).Returns(ridingCard);
            cards.Setup(c => c.GetCard(BoostedRidingCardId)).Returns(new NosCore.Data.StaticEntities.CardDto
            {
                CardId = BoostedRidingCardId, GroupId = RidingCardId, Duration = 150
            });
            cards.Setup(c => c.GetCardBCards(RidingCardId)).Returns(new List<NosCore.Data.StaticEntities.BCardDto>());
            Service = new GameObject.Services.TransformationService.TransformationService(
                World.Clock,
                World.Create<NosCore.GameObject.Services.ExperienceService.LevelService>(),
                Logger,
                World.LogLanguageLocalizer,
                World.WorldConfiguration,
                World.Create<GameObject.Services.SpeedCalculationService.SpeedCalculationService>(),
                SkillBar.Object,
                new Mock<NosCore.GameObject.Services.BattleService.IBattleStatsProvider>().Object,
                Buffs,
                cards.Object,
                World.Create<NosCore.GameObject.Services.BattleService.SkillCastService>(),
                Vitality.Object, World.UseReal<NosCore.GameObject.Services.MateService.IPetSkillBarService, NosCore.GameObject.Services.MateService.PetSkillBarService>()
                    .Create<NosCore.GameObject.Services.MateService.TeamPresenceService>(),
                World.Create<GameObject.Services.SpecialistGaugeService.ISpecialistGaugeService>(),
                World.Create<NosCore.GameObject.Services.BattleService.SunWolfService>(), World.Clock);
        }

        [TestMethod]
        public async Task RemovingSpShouldResetMorphValues()
        {
            await new Spec("Removing SP should reset morph values")
                .Given(CharacterHasSpEquipped)
                .WhenAsync(RemovingSp)
                .Then(MorphShouldBeReset)
                .And(SpCooldownShouldBeSet)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillStillCoolingLengthensTheSideEffect()
        {
            await new Spec("Taking the card off while one of its skills cools makes the side effect last ten seconds past it")
                .Given(CharacterHasSpEquipped)
                .And(ACardSkillWithA_SecondCooldownWasCastJustNow, 60)
                .WhenAsync(RemovingSp)
                .Then(TheSideEffectLasts_Seconds, 70)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSideEffectEndsOnTheGameClock()
        {
            await new Spec("Once the side effect has run its course the player is told and the cooldown bar clears")
                .Given(CharacterHasSpEquipped)
                .WhenAsync(RemovingSp)
                .And(_SecondsPass, 10)
                .Then(TheSideEffectIsAnnouncedAsGone)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSideEffectDoesNotEndEarly()
        {
            await new Spec("The cooldown bar stays until the whole side effect has passed")
                .Given(CharacterHasSpEquipped)
                .WhenAsync(RemovingSp)
                .And(_SecondsPass, 9)
                .Then(TheCooldownBarIsStillShown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AShortSkillCooldownAddsItsRemainingTime()
        {
            await new Spec("A card skill still cooling for five seconds makes the side effect fifteen")
                .Given(CharacterHasSpEquipped)
                .And(ACardSkillWithA_SecondCooldownWasCastJustNow, 5)
                .WhenAsync(RemovingSp)
                .Then(TheSideEffectLasts_Seconds, 15)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TakingTheCardOffEndsTheCardsThePlayerIsUnder()
        {
            await new Spec("Taking the card off ends the cards the player is under, and keeps a permanent one")
                .Given(CharacterHasSpEquipped)
                .AndAsync(ThePlayerIsUnderACardFromAMateAtLevel_, 71)
                .AndAsync(ThePlayerHoldsAPermanentCard)
                .WhenAsync(RemovingSp)
                .Then(ThePlayerIsNoLongerUnderTheCard)
                .And(ThePlayerStillHoldsThePermanentCard)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TakingTheCardOffCallsTheFalconBack()
        {
            await new Spec("A falcon sent after a target stops pursuing it once its master is no longer transformed")
                .Given(CharacterHasSpEquipped)
                .And(TheFalconPursuesAMonster)
                .WhenAsync(RemovingSp)
                .Then(TheFalconPursuesNobody)
                .ExecuteAsync();
        }

        private void TheFalconPursuesAMonster() => Session.Character.SendFalconAfter(
            Session.Character.MapInstance.SpawnMonster(new NosCore.Data.StaticEntities.NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 1000 }, 5, 5, false));

        private void TheFalconPursuesNobody() => Assert.AreEqual(0, Session.Character.FalconTargetId);

        [TestMethod]
        public async Task TakingTheCardOffWithdrawsWhatItOffered()
        {
            await new Spec("The skills a card has offered leave the screen with it and can no longer be cast")
                .Given(CharacterHasSpEquipped)
                .And(TheCardOffersAFollowUp)
                .WhenAsync(RemovingSp)
                .Then(NothingIsOfferedAnyMore)
                .ExecuteAsync();
        }

        private void TheCardOffersAFollowUp()
        {
            Session.Character.FollowUpSkillVnum = 1932;
            Session.Character.FollowUpExpiresAt = World.Clock.GetCurrentInstant().Plus(NodaTime.Duration.FromSeconds(5));
        }

        private void NothingIsOfferedAnyMore()
        {
            Assert.AreEqual(0, Session.Character.FollowUpSkillVnum);
            CollectionAssert.AreEqual(new long[] { 0, 1 }, Session.LastPackets.OfType<MscPacket>().Select(p => p.Unknown).ToList());
        }

        private void ACardSkillWithA_SecondCooldownWasCastJustNow(int seconds) =>
            Session.Character.Skills[1000] = new NosCore.GameObject.Services.BattleService.CharacterSkill
            {
                SkillVNum = 1000,
                Skill = new NosCore.Data.StaticEntities.SkillDto { SkillVNum = 1000, Class = 32, Cooldown = (short)(seconds * 10) },
                LastUse = World.Clock.GetCurrentInstant(),
            };

        private void _SecondsPass(int seconds) => World.Clock.AdvanceSeconds(seconds);

        private void TheSideEffectIsAnnouncedAsGone()
        {
            Assert.IsTrue(SpinWait.SpinUntil(() => Session.LastPackets.OfType<SdPacket>().Any(p => p.Cooldown == 0),
                TimeSpan.FromSeconds(30)), "the cooldown bar is cleared");
            Assert.IsTrue(Session.LastPackets.OfType<SayiPacket>().Any(p => p.Message == Game18NConstString.TransformationSideEffectGone));
        }

        private void TheCooldownBarIsStillShown() =>
            Assert.IsFalse(Session.LastPackets.OfType<SdPacket>().Any(p => p.Cooldown == 0));

        private void TheSideEffectLasts_Seconds(int seconds)
        {
            Assert.AreEqual(seconds, Session.Character.SpCooldown);
            PacketAssert.AreEqual(new SdPacket { Cooldown = (short)seconds }, Session.LastPackets.OfType<SdPacket>().Single());
        }

        [TestMethod]
        public async Task ACardWearingASkinTransformsIntoTheSkin()
        {
            await new Spec("Transforming with a card that wears a skin shows the skin's look, not the card's")
                .Given(TheChefCardWearingTheMasterchefSkinIsWorn)
                .WhenAsync(Transforming)
                .Then(TheMapIsSentTheMorph_, (int)MasterchefLook)
                .And(CharacterMorphShouldBe_, MasterchefLook)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlookersSeeTheTransformationFinish()
        {
            await new Spec("The map sees the transformed player's gear and the animation that ends the transformation")
                .Given(TheChefCardWearingTheMasterchefSkinIsWorn)
                .WhenAsync(Transforming)
                .Then(TheMapIsSentTheCharactersGear)
                .And(TheMapIsSentTheTransformationFinish)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheTransformingPlayerGetsTheirLinesInTheGamesOrder()
        {
            await new Spec("The transforming player gets their state, the look, the skills, the points, the level, then the finish")
                .Given(TheChefCardWearingTheMasterchefSkinIsWorn)
                .And(ThePlayerSeesWhatTheMapIsSent)
                .WhenAsync(Transforming)
                .Then(ThePlayerIsSentTheTransformationLinesInOrder)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheTransformingPlayerIsSentTheirOwnGear()
        {
            await new Spec("The transforming player is sent their own gear along with the map")
                .Given(TheChefCardWearingTheMasterchefSkinIsWorn)
                .And(ThePlayerSeesWhatTheMapIsSent)
                .WhenAsync(Transforming)
                .Then(TheMapIsSentTheCharactersGear)
                .And(ThePlayerIsSentTheirGear)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TransformingRecomputesTheMaximumHpAndMp()
        {
            await new Spec("Transforming recomputes the maximum HP and MP, which the card's points raise")
                .Given(TheChefCardWearingTheMasterchefSkinIsWorn)
                .WhenAsync(Transforming)
                .Then(TheMaximumHpAndMpAreRecomputed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UntransformingRecomputesTheMaximumHpAndMp()
        {
            await new Spec("Taking the card off recomputes the maximum HP and MP without the card's points")
                .Given(TheChefCardWearingTheMasterchefSkinIsWorn)
                .And(TheCardIsInUse)
                .WhenAsync(RemovingSp)
                .Then(TheMaximumHpAndMpAreRecomputed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheUntransformingPlayerGetsTheirLinesInTheGamesOrder()
        {
            await new Spec("Taking the card off sends the cooldown, the cards' end, the look, the finish, the skills, the points, the level, the gear and the stats")
                .Given(TheChefCardWearingTheMasterchefSkinIsWorn)
                .And(TheCardIsInUse)
                .And(ThePlayerIsAtLevel_, 90)
                .AndAsync(ThePlayerIsUnderACardFromAMateAtLevel_, 85)
                .And(ThePlayerSeesWhatTheMapIsSent)
                .WhenAsync(RemovingSp)
                .Then(ThePlayerIsSentTheUntransformationLinesInOrder)
                .And(ThePlayerIsNoLongerUnderTheCard)
                .And(TheEndOfTheCardIsNotAnnounced)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlookersSeeTheUntransformationFinish()
        {
            await new Spec("The map sees the look, the finish animation and the gear when a player takes the card off")
                .Given(TheChefCardWearingTheMasterchefSkinIsWorn)
                .And(TheCardIsInUse)
                .WhenAsync(RemovingSp)
                .Then(TheMapIsSentTheMorph_, 0)
                .And(TheMapIsSentTheTransformationFinish)
                .And(TheMapIsSentTheCharactersGear)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TransformingEndsTheCardsThePlayerIsUnder()
        {
            await new Spec("Transforming ends the cards the player is under first, silently, at the player's own level")
                .Given(TheChefCardWearingTheMasterchefSkinIsWorn)
                .And(ThePlayerIsAtLevel_, 76)
                .AndAsync(ThePlayerIsUnderACardFromAMateAtLevel_, 71)
                .And(ThePlayerSeesWhatTheMapIsSent)
                .WhenAsync(Transforming)
                .Then(TheCardIsTakenDownBeforeTheTransformationLines)
                .And(ThePlayerIsNoLongerUnderTheCard)
                .And(TheEndOfTheCardIsNotAnnounced)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TransformingGivesTheLowLevelCardBack()
        {
            await new Spec("A low-level player transforming loses the low-level card with the others and gets it back")
                .Given(TheChefCardWearingTheMasterchefSkinIsWorn)
                .And(ThePlayerIsAtLevel_, 76)
                .AndAsync(ThePlayerIsUnderTheLowLevelCard)
                .WhenAsync(Transforming)
                .AndAsync(TheStandingCardsAreRefreshed)
                .Then(ThePlayerIsUnderTheLowLevelCardAgain)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TakingTheCardOffGivesTheLowLevelCardBack()
        {
            await new Spec("A low-level player taking the card off loses the low-level card with the others and gets it back")
                .Given(CharacterHasSpEquipped)
                .And(ThePlayerIsAtLevel_, 76)
                .AndAsync(ThePlayerIsUnderTheLowLevelCard)
                .WhenAsync(RemovingSp)
                .AndAsync(TheStandingCardsAreRefreshed)
                .Then(ThePlayerIsUnderTheLowLevelCardAgain)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APermanentCardOutlivesTheTransformation()
        {
            await new Spec("A permanent card the player holds is kept through the transformation")
                .Given(TheChefCardWearingTheMasterchefSkinIsWorn)
                .AndAsync(ThePlayerHoldsAPermanentCard)
                .WhenAsync(Transforming)
                .Then(ThePlayerStillHoldsThePermanentCard)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GettingOffAMountShowsTheSkinAgain()
        {
            await new Spec("A transformed player who gets off a mount takes the skin's look back")
                .Given(TheChefCardWearingTheMasterchefSkinIsWorn)
                .AndAsync(Transforming)
                .AndAsync(CharacterIsVehicled)
                .WhenAsync(RemovingVehicle)
                .Then(CharacterMorphShouldBe_, MasterchefLook)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TransformingOnAMountGetsOffIt()
        {
            await new Spec("A rider who transforms stands on foot as the specialist")
                .Given(TheChefCardWearingTheMasterchefSkinIsWorn)
                .AndAsync(CharacterIsVehicled)
                .WhenAsync(Transforming)
                .Then(CharacterShouldNotBeVehicled)
                .And(CharacterMorphShouldBe_, MasterchefLook)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LosingTheTransformationOnAMountKeepsTheMountsLook()
        {
            await new Spec("A transformed rider whose transformation ends stays on the mount")
                .Given(TheChefCardWearingTheMasterchefSkinIsWorn)
                .AndAsync(Transforming)
                .AndAsync(CharacterIsVehicled)
                .WhenAsync(RemovingSp)
                .Then(CharacterShouldBeVehicled)
                .And(CharacterMorphShouldBe_, (short)2432)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChangingVehicleShouldSetVehicledState()
        {
            await new Spec("Changing vehicle should set vehicled state")
                .WhenAsync(ChangingToVehicle)
                .Then(CharacterShouldBeVehicled)
                .And(VehicleSpeedShouldBeSet)
                .And(TheSpeedTheClientSeesIsTheVehicles)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DismountingEndsTheSpeedBoost()
        {
            await new Spec("Dismounting ends the speed boost, so the next ride starts at the mount's own speed")
                .GivenAsync(CharacterIsVehicled)
                .AndAsync(TheMountIsBoosted)
                .WhenAsync(RemovingVehicle)
                .AndAsync(CharacterIsVehicled)
                .Then(TheBoostIsGone)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RemovingVehicleShouldResetState()
        {
            await new Spec("Removing vehicle should reset state")
                .GivenAsync(CharacterIsVehicled)
                .WhenAsync(RemovingVehicle)
                .Then(CharacterShouldNotBeVehicled)
                .And(VehicleSpeedShouldBeZero)
                .And(TheSpeedTheClientSeesIsBackOnFoot)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheTeamLeavesTheMapWhileItsOwnerRides()
        {
            var pet = await TeamPetOnTheMapAsync();

            await ChangingToVehicle();

            Assert.IsNull(pet.Entity);
        }

        [TestMethod]
        public async Task TheTeamComesBackWhenItsOwnerGetsOff()
        {
            var pet = await TeamPetOnTheMapAsync();
            await ChangingToVehicle();

            await RemovingVehicle();

            Assert.IsNotNull(pet.Entity);
        }

        [TestMethod]
        public async Task TheTeamsSkillBarsLeaveWhileItsOwnerRides()
        {
            await TeamPetOnTheMapAsync();
            var partner = TestMates.Partner(Session.Character.CharacterId);
            partner.SpecialistMorph = 2333;
            Session.Character.Mates[partner.MateTransportId] = partner;
            Session.LastPackets.Clear();

            await ChangingToVehicle();

            PacketAssert.AreEqual(new DpskiPacket { State = 1 }, Session.LastPackets.OfType<DpskiPacket>().Single());
            PacketAssert.AreEqual(new PetskiPacket { FirstSkillVNum = -3 }, Session.LastPackets.OfType<PetskiPacket>().Single());
        }

        [TestMethod]
        public async Task TheTeamKeepsItsCardsThroughARide()
        {
            var pet = await TeamPetOnTheMapAsync();
            await Buffs.ApplyAsync(pet.Entity.NotNull(), new NosCore.Data.StaticEntities.CardDto { CardId = 72, Duration = 3000 }, [], null);
            await Buffs.ApplyAsync(pet.Entity.NotNull(), new NosCore.Data.StaticEntities.CardDto { CardId = 73, Duration = 100 }, [], null);
            await ChangingToVehicle();
            Assert.HasCount(2, pet.GeneratePst().Buffs.NotNull());
            _SecondsPass(60);

            await RemovingVehicle();

            Assert.AreEqual(72, Buffs.GetActiveBuffs(pet.Entity.NotNull()).Single().CardId, "the other one ran out during the ride");
        }

        [TestMethod]
        public async Task APartnerInItsOwnFormHasNoSkillBarToTakeAway()
        {
            await TeamPetOnTheMapAsync();

            await ChangingToVehicle();

            Assert.IsEmpty(Session.LastPackets.OfType<DpskiPacket>());
        }

        [TestMethod]
        public async Task ThePetsSkillBarComesBackWhenItsOwnerGetsOff()
        {
            await TeamPetOnTheMapAsync();
            await ChangingToVehicle();
            Session.LastPackets.Clear();

            await RemovingVehicle();

            Assert.AreEqual(-1, Session.LastPackets.OfType<PetskiPacket>().Single().FirstSkillVNum);
        }

        private async Task<NosCore.GameObject.Services.MateService.Mate> TeamPetOnTheMapAsync()
        {
            var pet = TestMates.Pet(Session.Character.CharacterId);
            Session.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(Session.Character, Session.Character.MapInstance,
                Session.Character.PositionX, Session.Character.PositionY, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            return pet;
        }

        // VehicleSpeed alone changes nothing the player can feel: `cond` carries Speed, and Speed
        // was written once at login from the class table. Asserting only VehicleSpeed is what let
        // a mount that adds no speed look correct.
        private void TheSpeedTheClientSeesIsTheVehicles()
        {
            Assert.AreEqual(20, Session.Character.Speed);
            Assert.AreEqual(20, Session.Character.GenerateCond().Speed);
        }

        private void TheSpeedTheClientSeesIsBackOnFoot()
        {
            Assert.AreEqual(new SpeedService().GetSpeed(Session.Character.Class),
                Session.Character.Speed);
        }

        private const int YakWarriorLook = 1000446;

        [TestMethod]
        public async Task TheMapSeesThePlayerTakeAMonsterForm()
        {
            Session.Character.MapInstance.Sessions = Onlookers.Object;

            await Service.ChangeMonsterFormAsync(Session, YakWarriorLook);

            Assert.AreEqual(YakWarriorLook, Session.Character.MonsterMorph);
            TheMapIsSentTheMorph_(YakWarriorLook);
        }

        [TestMethod]
        public async Task TheMapSeesThePlayerLeaveTheMonsterForm()
        {
            Session.Character.MapInstance.Sessions = Onlookers.Object;
            await Service.ChangeMonsterFormAsync(Session, YakWarriorLook);

            await Service.RemoveMonsterFormAsync(Session);

            Assert.IsFalse(Session.Character.InMonsterForm);
            TheMapIsSentTheMorph_(0);
        }

        [TestMethod]
        public async Task TransformingIntoASpecialistEndsTheMonsterForm()
        {
            TheChefCardWearingTheMasterchefSkinIsWorn();
            Session.Character.TakeMonsterForm(YakWarriorLook);

            await Transforming();

            Assert.IsFalse(Session.Character.InMonsterForm);
            CharacterMorphShouldBe_(MasterchefLook);
        }

        private const short MasterchefLook = 37;

        private void TheChefCardWearingTheMasterchefSkinIsWorn()
        {
            var card = new SpecialistInstance(new GameObject.Services.ItemGenerationService.Item.Item
            {
                VNum = 4575, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist, Morph = 38
            }) { Skin = MasterchefLook, SpLevel = 1 };
            Session.Character.Hold(card, NoscorePocketType.Wear, (short)EquipmentType.Sp);
            Session.Character.MapInstance.Sessions = Onlookers.Object;
        }

        private Task Transforming() => Service.ChangeSpAsync(Session);

        private void CharacterMorphShouldBe_(short morph) => Assert.AreEqual(morph, Session.Character.Morph);

        private void TheMapIsSentTheMorph_(int morph) =>
            Assert.AreEqual(morph, Onlookers.Invocations.SelectMany(i => i.Arguments)
                .SelectMany(a => a is IEnumerable<IPacket> many ? many : a is IPacket one ? new[] { one } : [])
                .OfType<CModePacket>().Last().Morph);

        private IEnumerable<IPacket> SentToTheMap() => Onlookers.Invocations.SelectMany(i => i.Arguments)
            .SelectMany(a => a is IEnumerable<IPacket> many ? many : a is IPacket one ? new[] { one } : []);

        private void TheMapIsSentTheCharactersGear() =>
            PacketAssert.AreEqual(Session.Character.GenerateEq(), SentToTheMap().OfType<EqPacket>().Single());

        private void TheMapIsSentTheTransformationFinish() =>
            PacketAssert.AreEqual(new GuriPacket
            {
                Type = GuriPacketType.CharacterAnimation,
                Argument = (uint)VisualType.Player,
                EntityId = Session.Character.CharacterId,
                Value = 0,
                SecondValue = 0
            }, SentToTheMap().OfType<GuriPacket>().Single());

        // The player is on the map too, so the map's lines reach them in the same stream as their own.
        private void ThePlayerSeesWhatTheMapIsSent()
        {
            Onlookers.Setup(s => s.Broadcast(It.IsAny<IPacket[]>()))
                .Callback<IPacket[]>(Receive).Returns(Task.CompletedTask);
            Onlookers.Setup(s => s.Broadcast(It.IsAny<IPacket[]>(), It.IsAny<ISessionMatcher>()))
                .Callback<IPacket[], ISessionMatcher>((packets, matcher) =>
                {
                    if (matcher.Matches(Session.Channel.NotNull().Id))
                    {
                        Receive(packets);
                    }
                }).Returns(Task.CompletedTask);
            SkillBar.Setup(s => s.LoadSpecialistSkillsAsync(It.IsAny<NosCore.GameObject.Ecs.PlayerComponentBundle>(), It.IsAny<short>(), It.IsAny<byte>()))
                .Returns(() => Session.Character.SendPacketAsync(Session.Character.GenerateSki(true)));

            void Receive(IPacket[] packets)
            {
                foreach (var packet in packets)
                {
                    Session.LastPackets.Enqueue(packet);
                }
            }
        }

        private void ThePlayerIsSentTheTransformationLinesInOrder()
        {
            CollectionAssert.AreEqual(new[]
            {
                typeof(CondPacket), typeof(ScPacket), typeof(CModePacket), typeof(SkiPacket),
                typeof(SpPacket), typeof(LevPacket), typeof(EqPacket), typeof(StatPacket), typeof(EffectPacket), typeof(GuriPacket)
            }, TransformationLinesReceived());
            PacketAssert.AreEqual(Session.Character.GenerateEff(196), Session.LastPackets.OfType<EffectPacket>().Single());
        }

        private List<System.Type> TransformationLinesReceived() => Session.LastPackets
            .OfType<IPacket>()
            .Where(p => p is BfPacket or CondPacket or ScPacket or StatPacket or CModePacket or SkiPacket or SpPacket
                or LevPacket or EqPacket or EffectPacket or GuriPacket)
            .Select(p => p.GetType())
            .ToList();

        private void ThePlayerIsSentTheirGear() =>
            PacketAssert.AreEqual(Session.Character.GenerateEq(), Session.LastPackets.OfType<EqPacket>().Single());

        private void TheCardIsInUse()
        {
            Session.Character.Transform();
            Session.Character.Morph = MasterchefLook;
            SkillBar.Setup(s => s.UnloadSpecialistSkillsAsync(It.IsAny<NosCore.GameObject.Ecs.PlayerComponentBundle>()))
                .Returns(() => Session.Character.SendPacketAsync(Session.Character.GenerateSki(false)));
        }

        private void ThePlayerIsSentTheUntransformationLinesInOrder()
        {
            CollectionAssert.AreEqual(new[]
            {
                typeof(SayiPacket), typeof(SdPacket), typeof(BfPacket), typeof(CondPacket), typeof(ScPacket), typeof(CModePacket),
                typeof(GuriPacket), typeof(SkiPacket), typeof(SpPacket), typeof(LevPacket), typeof(EqPacket), typeof(StatPacket)
            }, Session.LastPackets.OfType<IPacket>()
                .Where(p => p is SayiPacket or SdPacket or BfPacket or CondPacket or ScPacket or CModePacket or GuriPacket
                    or SkiPacket or SpPacket or LevPacket or EqPacket or StatPacket)
                .Select(p => p.GetType()).ToList());
            PacketAssert.AreEqual(new SdPacket { Cooldown = 10 }, Session.LastPackets.OfType<SdPacket>().Single());
        }

        private const short MateBlessingCardId = 840;

        private void ThePlayerIsAtLevel_(int level) => Session.Character.Level = (byte)level;

        private async Task ThePlayerIsUnderACardFromAMateAtLevel_(int level)
        {
            var mate = await World.CreateSessionAsync();
            mate.Character.Level = (byte)level;
            await Buffs.ApplyAsync(Session.Character, new NosCore.Data.StaticEntities.CardDto { CardId = MateBlessingCardId, Duration = 3000 },
                new List<NosCore.Data.StaticEntities.BCardDto>(), mate.Character);
            Session.LastPackets.Clear();
        }

        private void TheCardIsTakenDownBeforeTheTransformationLines()
        {
            CollectionAssert.AreEqual(new[]
            {
                typeof(BfPacket), typeof(CondPacket), typeof(ScPacket), typeof(CModePacket), typeof(SkiPacket),
                typeof(SpPacket), typeof(LevPacket), typeof(EqPacket), typeof(StatPacket), typeof(EffectPacket), typeof(GuriPacket)
            }, TransformationLinesReceived());
            PacketAssert.AreEqual(new BfPacket
            {
                VisualType = VisualType.Player,
                VisualId = Session.Character.VisualId,
                Buff = new BfPacket.BuffElementSubPacket { ChargeValue = 0, BuffId = MateBlessingCardId, Duration = 0 },
                BuffLevel = 76,
            }, Session.LastPackets.OfType<BfPacket>().Single());
        }

        private Task ThePlayerIsUnderTheLowLevelCard()
        {
            var card = new NosCore.Data.StaticEntities.CardDto { CardId = LowLevelCardId, Duration = 30000 };
            Cards.Setup(c => c.GetTriggeredCard(NosCore.Data.Enumerations.Buff.CardTrigger.LowLevelCharacter)).Returns(card);
            Cards.Setup(c => c.GetCard(LowLevelCardId)).Returns(card);
            Cards.Setup(c => c.GetCardBCards(LowLevelCardId)).Returns(new List<NosCore.Data.StaticEntities.BCardDto>());
            return Buffs.ApplyAsync(Session.Character, card, new List<NosCore.Data.StaticEntities.BCardDto>(), Session.Character);
        }

        private Task TheStandingCardsAreRefreshed()
        {
            World.Inject<NosCore.GameObject.Services.BattleService.IBuffService>(Buffs);
            World.Inject(Cards.Object);
            return World.Create<NosCore.GameObject.Services.BattleService.StandingCards.StandingCardService>().RefreshAsync(Session.Character);
        }

        private void ThePlayerIsUnderTheLowLevelCardAgain() => Assert.IsTrue(Buffs.HasBuff(Session.Character, LowLevelCardId));

        private void ThePlayerIsNoLongerUnderTheCard() => Assert.IsFalse(Buffs.HasBuff(Session.Character, MateBlessingCardId));

        private void TheEndOfTheCardIsNotAnnounced() => Assert.IsFalse(
            Session.LastPackets.OfType<SayiPacket>().Any(p => p.Message is Game18NConstString.BuffLifted or Game18NConstString.LostSideEffect));

        private const short PermanentCardId = 999;

        private Task ThePlayerHoldsAPermanentCard() =>
            Buffs.ApplyPermanentAsync(Session.Character, new NosCore.Data.StaticEntities.CardDto { CardId = PermanentCardId },
                new List<NosCore.Data.StaticEntities.BCardDto>());

        private void ThePlayerStillHoldsThePermanentCard() => Assert.IsTrue(Buffs.HasBuff(Session.Character, PermanentCardId));

        private void CharacterHasSpEquipped()
        {
            Session.Character.Transform();
            Session.Character.Morph = 100;
            Session.Character.MorphUpgrade = 10;
            Session.Character.MorphDesign = 5;
        }

        [TestMethod]
        public async Task AMountWithARidingBuffGivesItWhileRidden()
        {
            await Riding(MountWithABuff);
            Assert.IsTrue(Buffs.HasBuff(Session.Character, RidingCardId));

            await Service.RemoveVehicleAsync(Session);
            Assert.IsFalse(Buffs.HasBuff(Session.Character, RidingCardId));
        }

        [TestMethod]
        public async Task DismountingEndsTheBuffABoostSwappedTheRidingBuffFor()
        {
            await Riding(MountWithABuff);
            await Buffs.ApplyAsync(Session.Character, new NosCore.Data.StaticEntities.CardDto
            {
                CardId = BoostedRidingCardId, GroupId = RidingCardId, Duration = 150
            }, new List<NosCore.Data.StaticEntities.BCardDto>(), Session.Character);
            Assert.IsFalse(Buffs.HasBuff(Session.Character, RidingCardId));

            await Service.RemoveVehicleAsync(Session);
            Assert.AreEqual(0, Buffs.GetActiveBuffs(Session.Character).Count);
        }

        [TestMethod]
        public async Task AMountWithoutARidingBuffGivesNone()
        {
            await Riding(5196);

            Assert.AreEqual(0, Buffs.GetActiveBuffs(Session.Character).Count);
        }

        private Task Riding(short vnum)
        {
            var mount = new GameObject.Services.ItemGenerationService.Item.Item { VNum = vnum, Speed = 20, Morph = 2432 };
            return Service.ChangeVehicleAsync(Session, mount, mount);
        }

        private async Task RemovingSp()
        {
            await Service.RemoveSpAsync(Session);
        }

        private async Task ChangingToVehicle()
        {
            var vehicleItem = new GameObject.Services.ItemGenerationService.Item.Item
            {
                VNum = 5196,
                Speed = 20,
                Morph = 2432,
                SecondMorph = 0
            };
            await Service.ChangeVehicleAsync(Session, vehicleItem, vehicleItem);
        }

        private async Task CharacterIsVehicled()
        {
            var vehicleItem = new GameObject.Services.ItemGenerationService.Item.Item
            {
                VNum = 5196,
                Speed = 20,
                SpeedBoost = 3,
                SpeedBoostDuration = 5,
                Morph = 2432,
                SecondMorph = 0
            };
            World.ItemList.RemoveAll(i => i.VNum == vehicleItem.VNum);
            World.ItemList.Add(vehicleItem);
            await Service.ChangeVehicleAsync(Session, vehicleItem, vehicleItem);
        }

        private async Task TheMountIsBoosted()
        {
            await Buffs.ApplyAsync(Session.Character,
                new NosCore.Data.StaticEntities.CardDto { CardId = BoostCardId },
                new List<NosCore.Data.StaticEntities.BCardDto>(), Session.Character, 5000);
        }

        private void TheBoostIsGone()
        {
            Assert.IsFalse(Buffs.HasBuff(Session.Character, BoostCardId));
            Assert.AreEqual(20, Session.Character.Speed);
        }

        private async Task RemovingVehicle()
        {
            await Service.RemoveVehicleAsync(Session);
        }

        private void MorphShouldBeReset()
        {
            Assert.AreEqual(0, Session.Character.Morph);
            Assert.AreEqual(0, Session.Character.MorphUpgrade);
            Assert.AreEqual(0, Session.Character.MorphDesign);
        }

        private void SpCooldownShouldBeSet()
        {
            Assert.AreEqual(10, Session.Character.SpCooldown);
            Assert.IsFalse(Session.Character.UseSp);
        }

        private void CharacterShouldBeVehicled()
        {
            Assert.IsTrue(Session.Character.IsVehicled);
        }

        private void VehicleSpeedShouldBeSet()
        {
            Assert.AreEqual((byte)20, Session.Character.VehicleSpeed);
        }

        private void CharacterShouldNotBeVehicled()
        {
            Assert.IsFalse(Session.Character.IsVehicled);
        }

        private void VehicleSpeedShouldBeZero()
        {
            Assert.AreEqual((byte)0, Session.Character.VehicleSpeed);
        }

        private void TheMaximumHpAndMpAreRecomputed()
        {
            Vitality.Verify(v => v.Refresh(It.IsAny<NosCore.GameObject.Ecs.PlayerComponentBundle>()), Times.Once);
        }
    }
}
