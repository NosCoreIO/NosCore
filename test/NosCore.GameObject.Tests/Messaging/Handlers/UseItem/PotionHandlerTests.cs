//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Map;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.StaticEntities;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.PotionService;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Ecs.Interfaces;
using Moq;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.Interfaces;
using NosCore.Networking.SessionGroup;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Data.Enumerations.Character;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class PotionHandlerTests
    {
        private TestWorld World;
        private const short PotionVNum = 1002;
        private ClientSession _session;
        private PotionHandler _handler;
        private InventoryItemInstance _potion;
        private readonly List<MapTypeMapDto> _mapTypeMaps = new();
        private readonly List<MapTypeDto> _mapTypes = new();
        private Mock<IEquipmentStatsService> _gear;
        private BuffService _buffs;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MaxHp = 1000;
            _session.Character.MaxMp = 800;
            _gear = World.Freeze<Mock<IEquipmentStatsService>>();
            _gear.Setup(g => g.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            _buffs = World.Create<BuffService>();
            _handler = new PotionHandler(World.InventoryService, new PotionCooldownService(_mapTypeMaps, _mapTypes, World.Clock),
                World.Create<RecoveryBonusService>(), _buffs);
        }

        [TestMethod]
        public async Task AHealthPotionRestoresItsHpAndIsConsumed()
        {
            await new Spec("A health potion adds its Hp and is used up")
                .Given(APotionRestoring_Hp_Mp, 300, 0)
                .And(CharacterHas_Hp_Mp, 500, 200)
                .WhenAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 800)
                .And(MpShouldBe_, 200)
                .And(PotionCountShouldBe_, 0)
                .And(TheStatBarShouldShow_Hp_Mp, 800, 200)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFoodRecoveryShellDoesNotBoostPotions()
        {
            await new Spec("An armour shell that makes food heal more leaves a potion's heal unchanged")
                .Given(APotionRestoring_Hp_Mp, 300, 0)
                .And(CharacterHas_Hp_Mp, 500, 200)
                .And(TheWornArmourMakesFoodHeal_PercentMore, 20)
                .WhenAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 800)
                .ExecuteAsync();
        }

        private void TheWornArmourMakesFoodHeal_PercentMore(int percent) =>
            _gear.Setup(g => g.Resolve(It.IsAny<IAliveEntity>()))
                .Returns(EquipmentStats.None with { FoodRecoveryPercent = percent });

        [TestMethod]
        public async Task ACardThatStopsHpRecoveryKeepsAHealthPotionInTheBag()
        {
            await new Spec("Under a no-HP-recovery card a health potion heals nothing and stays in the bag")
                .Given(APotionRestoring_Hp_Mp, 300, 0)
                .And(CharacterHas_Hp_Mp, 500, 200)
                .AndAsync(TheCharacterHolds_, BCardEffect.TimeCircleSkillsDisableHpRecovery)
                .WhenAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 500)
                .And(PotionCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACardThatStopsHpAndMpRecoveryKeepsAPotionInTheBag()
        {
            await new Spec("Under a no-HP/MP-recovery card a potion restores nothing and stays in the bag")
                .Given(APotionRestoring_Hp_Mp, 300, 100)
                .And(CharacterHas_Hp_Mp, 500, 200)
                .AndAsync(TheCharacterHolds_, BCardEffect.SummonedMonsterAttackNoHpMpRecovery)
                .WhenAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 500)
                .And(MpShouldBe_, 200)
                .And(PotionCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACardThatStopsHpRecoveryLeavesAPotionsMp()
        {
            await new Spec("Under a no-HP-recovery card a potion still restores its MP")
                .Given(APotionRestoring_Hp_Mp, 300, 100)
                .And(CharacterHas_Hp_Mp, 500, 200)
                .AndAsync(TheCharacterHolds_, BCardEffect.TimeCircleSkillsDisableHpRecovery)
                .WhenAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 500)
                .And(MpShouldBe_, 300)
                .And(PotionCountShouldBe_, 0)
                .ExecuteAsync();
        }

        private Task TheCharacterHolds_(BCardEffect effect) =>
            _buffs.ApplyAsync(_session.Character, new CardDto { CardId = 1, Duration = 600 },
                [new BCardDto { Type = effect.Type(), SubType = effect.SubType() }], null);

        [TestMethod]
        public async Task TheHpAPotionHealsFloatsOverTheCharacter()
        {
            await new Spec("The map is shown how much HP a potion healed")
                .Given(APotionRestoring_Hp_Mp, 300, 0)
                .And(CharacterHas_Hp_Mp, 500, 200)
                .WhenAsync(DrinkingThePotion)
                .Then(TheMapIsShownAHealOf_, 300)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheNumberShownIsOnlyTheHpThatWasMissing()
        {
            await new Spec("A potion stronger than the missing HP shows only what it filled")
                .Given(APotionRestoring_Hp_Mp, 300, 0)
                .And(CharacterHas_Hp_Mp, 879, 200)
                .WhenAsync(DrinkingThePotion)
                .Then(TheMapIsShownAHealOf_, 121)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AManaPotionShowsNoNumber()
        {
            await new Spec("A potion that only restores MP floats no number")
                .Given(APotionRestoring_Hp_Mp, 0, 300)
                .And(CharacterHas_Hp_Mp, 500, 200)
                .WhenAsync(DrinkingThePotion)
                .Then(MpShouldBe_, 500)
                .And(NoHealIsShown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GearThatBoostsRecoveryItemsMakesThePotionHealMore()
        {
            await new Spec("Gear raising recovery items by 20% makes a 300 Hp potion heal 360")
                .Given(APotionRestoring_Hp_Mp, 300, 0)
                .And(CharacterWearsGearBoostingRecoveryBy_Percent, 20)
                .And(CharacterHas_Hp_Mp, 100, 200)
                .WhenAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 460)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ImprovedPotionsMakeAMembersPotionHealMore()
        {
            await new Spec("A family with Improved Potions at 10% makes a 300 Hp potion heal 330")
                .Given(APotionRestoring_Hp_Mp, 300, 0)
                .And(TheCharactersFamilyRaisesPotionsBy_AndFoodBy_Percent, (short)10, (short)0)
                .And(CharacterHas_Hp_Mp, 100, 200)
                .WhenAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 430)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ImprovedFoodLeavesPotionsAlone()
        {
            await new Spec("Improved food and snacks do not raise a potion")
                .Given(APotionRestoring_Hp_Mp, 300, 0)
                .And(TheCharactersFamilyRaisesPotionsBy_AndFoodBy_Percent, (short)0, (short)15)
                .And(CharacterHas_Hp_Mp, 100, 200)
                .WhenAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 400)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ImprovedPotionsLeaveAMooncakeAlone()
        {
            await new Spec("An event food that heals like a potion is not a potion for the family boost")
                .Given(A_Restoring_Hp_Mp, ItemType.Event, 300, 0)
                .And(TheCharactersFamilyRaisesPotionsBy_AndFoodBy_Percent, (short)10, (short)0)
                .And(CharacterHas_Hp_Mp, 100, 200)
                .WhenAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 400)
                .ExecuteAsync();
        }

        private void TheCharactersFamilyRaisesPotionsBy_AndFoodBy_Percent(short potions, short food) =>
            _session.Character.Family = new NosCore.GameObject.Services.FamilyService.Family
            {
                FamilyId = 1, Name = "Testers", PotionRecoveryPercent = potions, FoodRecoveryPercent = food,
            };

        [TestMethod]
        public async Task ACardThatWeakensRecoveryItemsMakesThePotionHealLess()
        {
            await new Spec("A card lowering recovery items by 25% makes a 300 Hp potion heal 225")
                .Given(APotionRestoring_Hp_Mp, 300, 0)
                .And(CharacterHoldsACardWeakeningRecoveryBy_Percent, 25)
                .And(CharacterHas_Hp_Mp, 100, 200)
                .WhenAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 325)
                .ExecuteAsync();
        }

        private void CharacterHoldsACardWeakeningRecoveryBy_Percent(int percent) =>
            _gear.Setup(g => g.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None with
            {
                BCards = [new BCardDto { Type = BCardType.CardType.LeonaPassiveSkill, SubType = 22, FirstData = (short)percent }],
            });

        private void CharacterWearsGearBoostingRecoveryBy_Percent(int percent) =>
            _gear.Setup(g => g.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None with
            {
                BCards = [new BCardDto { Type = BCardType.CardType.LeonaPassiveSkill, SubType = 21, FirstData = (short)percent }],
            });

        [TestMethod]
        public async Task ARecoveryPotionRestoresHpAndMp()
        {
            await new Spec("A recovery potion adds both its Hp and its Mp")
                .Given(APotionRestoring_Hp_Mp, 300, 300)
                .And(CharacterHas_Hp_Mp, 100, 100)
                .WhenAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 400)
                .And(MpShouldBe_, 400)
                .And(PotionCountShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task HealingStopsAtTheMaximum()
        {
            await new Spec("A potion never lifts HP or MP past the character's maximum")
                .Given(APotionRestoring_Hp_Mp, 1000, 1000)
                .And(CharacterHas_Hp_Mp, 900, 790)
                .WhenAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 1000)
                .And(MpShouldBe_, 800)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APotionThatWouldRestoreNothingIsKept()
        {
            await new Spec("A health potion at full HP is not used up, even with MP missing")
                .Given(APotionRestoring_Hp_Mp, 300, 0)
                .And(CharacterHas_Hp_Mp, 1000, 200)
                .WhenAsync(DrinkingThePotion)
                .Then(PotionCountShouldBe_, 1)
                .And(NoStatBarShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADeadCharacterCannotDrink()
        {
            await new Spec("A dead character's potion is not used and heals nothing")
                .Given(APotionRestoring_Hp_Mp, 300, 300)
                .And(CharacterHas_Hp_Mp, 0, 0)
                .And(TheCharacterIsDead)
                .WhenAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 0)
                .And(PotionCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APotionWithoutFlatValuesIsLeftAlone()
        {
            await new Spec("A potion carrying no Hp or Mp of its own is not handled here")
                .Given(APotionRestoring_Hp_Mp, 0, 0)
                .And(CharacterHas_Hp_Mp, 100, 100)
                .WhenAsync(DrinkingThePotion)
                .Then(PotionCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FoodIsNotAPotion()
        {
            await new Spec("Food carries Hp and Mp too, but heals over time elsewhere")
                .Given(A_Restoring_Hp_Mp, ItemType.Food, 300, 300)
                .And(CharacterHas_Hp_Mp, 100, 100)
                .WhenAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 100)
                .And(PotionCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMooncakeRestoresLikeAPotion()
        {
            await new Spec("An event food with Hp and Mp heals at once and is used up")
                .Given(A_Restoring_Hp_Mp, ItemType.Event, 300, 300)
                .And(CharacterHas_Hp_Mp, 100, 100)
                .WhenAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 400)
                .And(MpShouldBe_, 400)
                .And(PotionCountShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEventItemWithoutHpOrMpIsNotDrunk()
        {
            await new Spec("An event item that restores nothing is left to its own handler")
                .Given(A_Restoring_Hp_Mp, ItemType.Event, 0, 0)
                .And(CharacterHas_Hp_Mp, 100, 100)
                .WhenAsync(DrinkingThePotion)
                .Then(PotionCountShouldBe_, 1)
                .And(NoStatBarShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASecondPotionWithinTheDelayIsKept()
        {
            await new Spec("A potion drunk before the map's potion delay is over heals nothing and is kept")
                .Given(_PotionsRestoring_Hp, 2, 100)
                .And(CharacterHas_Hp_Mp, 100, 100)
                .WhenAsync(DrinkingThePotion)
                .AndAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 200)
                .And(PotionCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PotionsDrunkAtTheAllowedRateAllWork()
        {
            await new Spec("Potions drunk once the map's potion delay is over each heal")
                .Given(_PotionsRestoring_Hp, 3, 100)
                .And(CharacterHas_Hp_Mp, 100, 100)
                .WhenAsync(DrinkingThePotion)
                .And(_MillisecondsPass, 300)
                .AndAsync(DrinkingThePotion)
                .And(_MillisecondsPass, 300)
                .AndAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 400)
                .And(PotionCountShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMapTypeWithALongerDelayHoldsTheNextPotionBack()
        {
            await new Spec("On a map whose type sets a 5 s potion delay, a potion one second later is kept and one after the delay heals")
                .Given(TheCharactersMapHasAPotionDelayOf_Ms, (short)5000)
                .And(_PotionsRestoring_Hp, 3, 100)
                .And(CharacterHas_Hp_Mp, 100, 100)
                .WhenAsync(DrinkingThePotion)
                .And(_MillisecondsPass, 1000)
                .AndAsync(DrinkingThePotion)
                .And(_MillisecondsPass, 4000)
                .AndAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 300)
                .And(PotionCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFullHealthPotionFillsTheHpBar()
        {
            await new Spec("A potion that restores all HP fills the bar whatever its Hp says")
                .Given(AFullRestorePotion_Hp_Mp, true, false)
                .And(CharacterHas_Hp_Mp, 10, 20)
                .WhenAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 1000)
                .And(MpShouldBe_, 20)
                .And(PotionCountShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFullRecoveryPotionFillsBothBars()
        {
            await new Spec("A potion that restores all HP and MP fills both bars")
                .Given(AFullRestorePotion_Hp_Mp, true, true)
                .And(CharacterHas_Hp_Mp, 10, 20)
                .WhenAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 1000)
                .And(MpShouldBe_, 800)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFullRestorePotionIsRefusedOnAPvpMap()
        {
            await new Spec("On a PvP map a full restore potion is refused and kept")
                .Given(AFullRestorePotion_Hp_Mp, true, true)
                .And(CharacterHas_Hp_Mp, 10, 20)
                .And(TheMapIsPvp)
                .WhenAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 10)
                .And(PotionCountShouldBe_, 1)
                .And(ThePlayerIsToldItCannotBeUsedInPvp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFullRestorePotionIsRefusedInAct4()
        {
            await new Spec("In Act 4 a full restore potion is refused and kept")
                .Given(AFullRestorePotion_Hp_Mp, false, true)
                .And(CharacterHas_Hp_Mp, 10, 20)
                .And(TheMapIsInAct4)
                .WhenAsync(DrinkingThePotion)
                .Then(MpShouldBe_, 20)
                .And(PotionCountShouldBe_, 1)
                .And(ThePlayerIsToldItCannotBeUsedInPvp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOrdinaryPotionStillWorksInAct4()
        {
            await new Spec("A potion with a flat Hp still heals in Act 4")
                .Given(APotionRestoring_Hp_Mp, 300, 0)
                .And(CharacterHas_Hp_Mp, 100, 100)
                .And(TheMapIsInAct4)
                .WhenAsync(DrinkingThePotion)
                .Then(HpShouldBe_, 400)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOrdinaryPotionHealsTheTeamToo()
        {
            await new Spec("A 300 Hp potion also heals each team mate still standing by 300")
                .Given(APotionRestoring_Hp_Mp, 300, 0)
                .And(CharacterHas_Hp_Mp, 500, 200)
                .AndAsync(ATeam_WithHp_OutOf_, MateType.Pet, 400, 1000)
                .AndAsync(ATeam_WithHp_OutOf_, MateType.Partner, 400, 1000)
                .WhenAsync(DrinkingThePotion)
                .Then(Every_ShouldHaveHp_, MateType.Pet, 700)
                .And(Every_ShouldHaveHp_, MateType.Partner, 700)
                .And(TheMapIsShownAHealOf_OverEveryMate, 300)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheTeamsNumbersComeBetweenTheDrinkersAndTheBars()
        {
            await new Spec("The drinker's number comes first, then the pet's, then the bars, the bag and the pet's bar")
                .Given(APotionRestoring_Hp_Mp, 300, 0)
                .And(CharacterHas_Hp_Mp, 500, 200)
                .AndAsync(ATeam_WithHp_OutOf_, MateType.Pet, 400, 1000)
                .And(TheDrinkerSeesWhatTheMapIsShown)
                .WhenAsync(DrinkingThePotion)
                .Then(TheDrinkerIsSentTheHealsThenTheBarsThenTheBag)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMateIsOnlyHealedWhatItIsMissing()
        {
            await new Spec("A pet missing 50 HP is healed 50 by a 300 Hp potion")
                .Given(APotionRestoring_Hp_Mp, 300, 0)
                .And(CharacterHas_Hp_Mp, 500, 200)
                .AndAsync(ATeam_WithHp_OutOf_, MateType.Pet, 950, 1000)
                .WhenAsync(DrinkingThePotion)
                .Then(Every_ShouldHaveHp_, MateType.Pet, 1000)
                .And(TheMapIsShownAHealOf_OverEveryMate, 50)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMateAtFullHealthShowsNoNumber()
        {
            await new Spec("A pet with nothing missing floats no number")
                .Given(APotionRestoring_Hp_Mp, 300, 0)
                .And(CharacterHas_Hp_Mp, 500, 200)
                .AndAsync(ATeam_WithHp_OutOf_, MateType.Pet, 1000, 1000)
                .WhenAsync(DrinkingThePotion)
                .Then(NoMateHealIsShown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AManaPotionLeavesTheTeamAlone()
        {
            await new Spec("A potion with no Hp heals no team mate")
                .Given(APotionRestoring_Hp_Mp, 0, 300)
                .And(CharacterHas_Hp_Mp, 500, 200)
                .AndAsync(ATeam_WithHp_OutOf_, MateType.Pet, 400, 1000)
                .WhenAsync(DrinkingThePotion)
                .Then(Every_ShouldHaveHp_, MateType.Pet, 400)
                .And(NoMateHealIsShown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMateOutsideTheTeamIsNotHealed()
        {
            await new Spec("A pet out on the map but not in the team keeps its HP")
                .Given(APotionRestoring_Hp_Mp, 300, 0)
                .And(CharacterHas_Hp_Mp, 500, 200)
                .AndAsync(ATeam_WithHp_OutOf_, MateType.Pet, 400, 1000)
                .And(ThePetLeavesTheTeam)
                .WhenAsync(DrinkingThePotion)
                .Then(Every_ShouldHaveHp_, MateType.Pet, 400)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFullRecoveryPotionFillsTheTeamsBarsToo()
        {
            await new Spec("A potion that restores everything also fills the bars of a standing team mate, but leaves a fallen one down")
                .Given(AFullRestorePotion_Hp_Mp, true, true)
                .And(CharacterHas_Hp_Mp, 10, 20)
                .AndAsync(ATeam_WithHp_OutOf_, MateType.Pet, 400, 1000)
                .AndAsync(ATeam_WithHp_OutOf_, MateType.Partner, 0, 1000)
                .And(EveryMatesManaIs_, 3)
                .WhenAsync(DrinkingThePotion)
                .Then(Every_ShouldHaveHp_, MateType.Pet, 1000)
                .And(Every_ShouldHaveMp_, MateType.Pet, 10)
                .And(Every_ShouldHaveHp_, MateType.Partner, 0)
                .And(OnlyThePetsBarIsShown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFullHealthPotionLeavesTheTeamsMana()
        {
            await new Spec("A potion that restores all HP leaves a team mate's MP as it was")
                .Given(AFullRestorePotion_Hp_Mp, true, false)
                .And(CharacterHas_Hp_Mp, 10, 20)
                .AndAsync(ATeam_WithHp_OutOf_, MateType.Pet, 400, 1000)
                .And(EveryMatesManaIs_, 3)
                .WhenAsync(DrinkingThePotion)
                .Then(Every_ShouldHaveHp_, MateType.Pet, 1000)
                .And(Every_ShouldHaveMp_, MateType.Pet, 3)
                .ExecuteAsync();
        }

        private void EveryMatesManaIs_(int mp)
        {
            foreach (var mate in _session.Character.Mates.Values)
            {
                var entity = mate.Entity.NotNull();
                entity.Mp = mp;
            }
        }

        private void Every_ShouldHaveMp_(MateType type, int mp)
        {
            foreach (var mate in _session.Character.Mates.Values.Where(m => m.MateType == type))
            {
                Assert.AreEqual(mp, mate.Entity.NotNull().Mp);
            }
        }

        private void OnlyThePetsBarIsShown()
        {
            var pet = _session.Character.Mates.Values.Single(m => m.MateType == MateType.Pet);
            PacketAssert.AreEqual(pet.GeneratePst(), _session.LastPackets.OfType<PstPacket>().Single());
        }

        private async Task ATeam_WithHp_OutOf_(MateType type, int hp, int maxHp)
        {
            var mate = type == MateType.Pet
                ? TestMates.Pet(_session.Character.CharacterId)
                : TestMates.Partner(_session.Character.CharacterId);
            mate.Hp = hp;
            mate.LevelMaxHp = maxHp;
            _session.Character.Mates[mate.MateTransportId] = mate;
            await mate.SpawnAsync(_session.Character, _session.Character.MapInstance,
                _session.Character.PositionX, _session.Character.PositionY, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
        }

        private void ThePetLeavesTheTeam()
        {
            foreach (var mate in _session.Character.Mates.Values.Where(m => m.MateType == MateType.Pet))
            {
                mate.IsTeamMember = false;
            }
        }

        private void Every_ShouldHaveHp_(MateType type, int hp)
        {
            foreach (var mate in _session.Character.Mates.Values.Where(m => m.MateType == type))
            {
                Assert.AreEqual(hp, mate.CurrentHp);
            }
        }

        private void TheMapIsShownAHealOf_OverEveryMate(int amount)
        {
            var shown = _session.Character.MapInstance.LastPackets.OfType<RcPacket>()
                .Where(rc => rc.VisualType == VisualType.Npc).ToList();
            Assert.AreEqual(_session.Character.Mates.Count, shown.Count);
            foreach (var mate in _session.Character.Mates.Values)
            {
                PacketAssert.AreEqual(new RcPacket
                {
                    VisualType = VisualType.Npc,
                    VisualId = mate.MateTransportId,
                    HealAmount = amount,
                    Unknown = 0
                }, shown.Single(rc => rc.VisualId == mate.MateTransportId));
            }
        }

        private void NoMateHealIsShown() =>
            Assert.IsFalse(_session.Character.MapInstance.LastPackets.OfType<RcPacket>().Any(rc => rc.VisualType == VisualType.Npc));

        // The drinker is on the map, so what the map is shown reaches them in the same stream.
        private void TheDrinkerSeesWhatTheMapIsShown()
        {
            var map = new Mock<ISessionGroup>();
            map.Setup(s => s.Broadcast(It.IsAny<IPacket[]>()))
                .Callback<IPacket[]>(Receive).Returns(Task.CompletedTask);
            map.Setup(s => s.Broadcast(It.IsAny<IPacket[]>(), It.IsAny<ISessionMatcher>()))
                .Callback<IPacket[], ISessionMatcher>((packets, _) => Receive(packets)).Returns(Task.CompletedTask);
            _session.Character.MapInstance.Sessions = map.Object;

            void Receive(IPacket[] packets)
            {
                foreach (var packet in packets)
                {
                    _session.LastPackets.Enqueue(packet);
                }
            }
        }

        private void TheDrinkerIsSentTheHealsThenTheBarsThenTheBag()
        {
            var pet = _session.Character.Mates.Values.Single();
            var received = _session.LastPackets
                .Where(p => p is RcPacket or StatPacket or IvnPacket or PstPacket).ToList();
            Assert.AreEqual(5, received.Count);
            PacketAssert.AreEqual(new RcPacket
            {
                VisualType = VisualType.Player, VisualId = _session.Character.VisualId, HealAmount = 300, Unknown = 0
            }, received[0] as RcPacket);
            PacketAssert.AreEqual(new RcPacket
            {
                VisualType = VisualType.Npc, VisualId = pet.MateTransportId, HealAmount = 300, Unknown = 0
            }, received[1] as RcPacket);
            PacketAssert.AreEqual(_session.Character.GenerateStat(), received[2] as StatPacket);
            Assert.IsInstanceOfType<IvnPacket>(received[3]);
            PacketAssert.AreEqual(pet.GeneratePst(), received[4] as PstPacket);
        }

        private void AFullRestorePotion_Hp_Mp(bool hp, bool mp)
        {
            APotionRestoring_Hp_Mp(0, 0);
            _potion.ItemInstance.Item.RestoresAllHp = hp;
            _potion.ItemInstance.Item.RestoresAllMp = mp;
        }

        private void TheMapIsPvp() => _session.Character.MapInstance.IsPvp = true;

        private void TheMapIsInAct4() => _session.Character.MapInstance.IsAct4 = true;

        private void ThePlayerIsToldItCannotBeUsedInPvp() =>
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.CanNotUseInPvp },
                _session.LastPackets.OfType<MsgiPacket>().Single());

        private void TheCharactersMapHasAPotionDelayOf_Ms(short delay)
        {
            _mapTypes.Add(new MapTypeDto { MapTypeId = MapTypeType.Act52, PotionDelay = delay });
            _mapTypeMaps.Add(new MapTypeMapDto { MapId = _session.Character.MapInstance.Map.MapId, MapTypeId = MapTypeType.Act52 });
        }

        private void _MillisecondsPass(int ms) => World.Clock.Advance(Duration.FromMilliseconds(ms));

        [TestMethod]
        public async Task TheLastPotionOfAStackLeavesItsSlotEmpty()
        {
            await new Spec("Drinking the last potion of a stack shows its slot empty, not the potion with none left")
                .Given(APotionRestoring_Hp_Mp, 300, 0)
                .And(CharacterHas_Hp_Mp, 500, 200)
                .WhenAsync(DrinkingThePotion)
                .Then(ThePotionsSlotShouldBeShownEmpty)
                .ExecuteAsync();
        }

        private void ThePotionsSlotShouldBeShownEmpty()
        {
            var shown = _session.LastPackets.OfType<IvnPacket>().SelectMany(p => p.IvnSubPackets ?? []).OfType<IvnSubPacket>()
                .Last(i => i.Slot == 0);
            Assert.AreNotEqual(PotionVNum, shown.VNum);
        }

        private void _PotionsRestoring_Hp(int amount, int hp)
        {
            A_Restoring_Hp_Mp(ItemType.Potion, hp, 0);
            _potion.ItemInstance.Amount = (short)amount;
        }

        private void APotionRestoring_Hp_Mp(int hp, int mp) => A_Restoring_Hp_Mp(ItemType.Potion, hp, mp);

        private void A_Restoring_Hp_Mp(ItemType itemType, int hp, int mp)
        {
            var item = new Item
            {
                VNum = PotionVNum,
                Type = NoscorePocketType.Main,
                ItemType = itemType,
                Hp = (short)hp,
                Mp = (short)mp,
            };
            var instance = new ItemInstance(item) { Amount = 1 };
            _potion = _session.Character.Hold(instance, NoscorePocketType.Main, 0);
        }

        private void CharacterHas_Hp_Mp(int hp, int mp)
        {
            _session.Character.Hp = hp;
            _session.Character.Mp = mp;
        }

        private void TheCharacterIsDead() => _session.Character.IsAlive = false;

        private async Task DrinkingThePotion()
        {
            _session.LastPackets.Clear();
            await _handler.HandleRoutedAsync(ItemUse.By(_session, _potion, mode: 1));
        }

        private void HpShouldBe_(int expected) => Assert.AreEqual(expected, _session.Character.Hp);

        private void MpShouldBe_(int expected) => Assert.AreEqual(expected, _session.Character.Mp);

        private void PotionCountShouldBe_(int expected) =>
            Assert.AreEqual(expected, _session.Character.Inventory.CountItem(PotionVNum));

        private void TheStatBarShouldShow_Hp_Mp(int hp, int mp)
        {
            var stat = _session.LastPackets.OfType<StatPacket>().LastOrDefault();
            Assert.IsNotNull(stat);
            Assert.AreEqual(hp, stat.Hp);
            Assert.AreEqual(mp, stat.Mp);
        }

        private void TheMapIsShownAHealOf_(int amount) =>
            PacketAssert.AreEqual(new RcPacket
            {
                VisualType = VisualType.Player,
                VisualId = _session.Character.VisualId,
                HealAmount = amount,
                Unknown = 0
            }, _session.Character.MapInstance.LastPackets.OfType<RcPacket>().Single());

        private void NoHealIsShown() => Assert.IsFalse(_session.Character.MapInstance.LastPackets.OfType<RcPacket>().Any());

        private void NoStatBarShouldBeSent() => Assert.IsFalse(_session.LastPackets.OfType<StatPacket>().Any());
    }
}
