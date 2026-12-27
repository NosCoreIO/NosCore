//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.EquipmentUpgradeService;
using NosCore.Data.Enumerations;
using FamilyLogType = NosCore.Data.Enumerations.Family.FamilyLogType;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.ExchangeService;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using NosCore.GameObject.Services.BattleService;
using NosCore.Data.Enumerations.Audit;

namespace NosCore.GameObject.Tests.Services.UpgradeService
{
    [TestClass]
    public class EquipmentUpgradeOperationTests
    {
        private TestWorld World;
        private const short ArmorVNum = 1;
        private const short CellonVNum = 1014;
        private const short SmallGemVNum = 1015;
        private const short FullGemVNum = 1016;
        private const short ScrollVNum = 1218;
        private const short EventScrollVNum = 9458;
        private const short DimensionalForceVNum = 2774;
        private const short ShardVNum = 2748;

        private ClientSession _session;
        private Mock<IRandomProvider> _random;
        private Mock<IUpgradeAnnouncementService> _announcements;
        private Mock<IFamilyLogService> _familyLog;
        private readonly List<object[]> _familyEntries = new();
        private UpgradeItemOperation _unprotected;
        private UpgradeItemProtectedOperation _protected;
        private InventoryItemInstance _wearable;
        private IReadOnlyList<IPacket> _result;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _random = new Mock<IRandomProvider>();
            _announcements = new Mock<IUpgradeAnnouncementService>();
            _familyLog = new Mock<IFamilyLogService>();
            _familyLog.Setup(l => l.AddAsync(It.IsAny<long>(), It.IsAny<FamilyLogType>(), It.IsAny<object[]>()))
                .Callback((long familyId, FamilyLogType type, object[] arguments) =>
                    _familyEntries.Add(new object[] { familyId, type }.Concat(arguments).ToArray()))
                .Returns(Task.CompletedTask);
            _unprotected = new UpgradeItemOperation(World.InventoryService, _random.Object, World.ActionLog.Object,
                new EquipmentUpgradeService(), UpgradeMaterials.Catalog(), _announcements.Object, _familyLog.Object);
            _protected = new UpgradeItemProtectedOperation(World.InventoryService, _random.Object, World.ActionLog.Object,
                new EquipmentUpgradeService(), UpgradeMaterials.Catalog(), _announcements.Object, _familyLog.Object);
        }

        [TestMethod]
        public async Task SuccessAtUpgradeZeroIncrementsAndChargesCellonAndGem()
        {
            await new Spec("Successful upgrade at +0 increments to +1, consumes cellon+gem, charges 500 gold")
                .Given(WearableAtUpgrade_, (byte)0)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillSucceed)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)1)
                .And(WearableShouldNotBeFixed)
                .And(CellonRemainingShouldBe_, (short)980)
                .And(SmallGemRemainingShouldBe_, (short)9)
                .And(GoldShouldBe_, 99_500L)
                .And(PaymentSendsNoChatLine)
                .And(TheUpgradeIsRecordedAs_, PlayerActionType.UpgradeSucceeded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemReachingTenIsAnnouncedToEveryone()
        {
            await new Spec("An item upgraded to +10 is announced to every player")
                .Given(WearableAtUpgrade_, (byte)9)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 10_000_000L)
                .And(NextRollWillBe_, 0.99999)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)10)
                .And(TheUpgradeShouldBeAnnouncedAt_, (byte)10)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemBelowTenIsNotAnnounced()
        {
            await new Spec("An item upgraded to +9 is not announced")
                .Given(WearableAtUpgrade_, (byte)8)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 10_000_000L)
                .And(NextRollWillSucceed)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)9)
                .And(NothingShouldBeAnnounced)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemReachingFiveIsWrittenToTheFamilyHistory()
        {
            await new Spec("An item upgraded to +5 by a family member is written to the family history")
                .Given(WearableAtUpgrade_, (byte)4)
                .And(CharacterIsInFamily_, 7L)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 10_000_000L)
                .And(NextRollWillBe_, 0.99999)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)5)
                .And(FamilyHistoryShouldRecordTheItemAt_, (byte)5)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemBelowFiveIsNotWrittenToTheFamilyHistory()
        {
            await new Spec("An item upgraded to +4 leaves the family history alone")
                .Given(WearableAtUpgrade_, (byte)3)
                .And(CharacterIsInFamily_, 7L)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 10_000_000L)
                .And(NextRollWillBe_, 0.99999)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)4)
                .And(FamilyHistoryShouldBeUntouched)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFixedRollIsNotWrittenToTheFamilyHistory()
        {
            await new Spec("A fixed roll at +5 leaves the family history alone")
                .Given(WearableAtUpgrade_, (byte)5)
                .And(CharacterIsInFamily_, 7L)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 10_000_000L)
                .And(NextRollWillBe_, 0.10)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(WearableShouldBeFixed)
                .And(FamilyHistoryShouldBeUntouched)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FixedRollLocksTheItem()
        {
            await new Spec("A roll inside the Fixed band sets IsFixed=true and consumes materials")
                .Given(WearableAtUpgrade_, (byte)5)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 1_000_000L)
                .And(NextRollWillBe_, 0.10)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)5)
                .And(WearableShouldBeFixed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UnprotectedFailureDestroysTheWearable()
        {
            await new Spec("Unprotected failure destroys the wearable and charges materials")
                .Given(WearableAtUpgrade_, (byte)5)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 1_000_000L)
                .And(NextRollWillBe_, 0.50)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(SourceSlotShouldBeEmpty)
                .And(TheUpgradeIsRecordedAs_, PlayerActionType.UpgradeFailed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ProtectedFailureRollConsumesScrollButDoesNotLockTheItem()
        {
            await new Spec("Protected failure consumes the scroll and leaves the wearable unlocked")
                .Given(WearableAtUpgrade_, (byte)5)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 1_000_000L)
                .And(NextRollWillBe_, 0.50)
                .WhenAsync(ProtectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)5)
                .And(WearableShouldNotBeFixed)
                .And(ScrollShouldHaveBeenConsumed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task HighRareItemUsesTheSameFailureBand()
        {
            await new Spec("Rare 8 at +7 with roll 0.50 destroys the item, as for any rarity")
                .Given(HighRareWearableAtUpgrade_, (byte)7)
                .And(MaterialsInInventory)
                .And(MoreCellaPowder)
                .And(CharacterHasGold_, 10_000_000L)
                .And(NextRollWillBe_, 0.50)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(SourceSlotShouldBeEmpty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task HighRareItemUsesTheSameFixedBand()
        {
            await new Spec("Rare 8 at +7 with roll 0.02 locks the item, as for any rarity")
                .Given(HighRareWearableAtUpgrade_, (byte)7)
                .And(MaterialsInInventory)
                .And(MoreCellaPowder)
                .And(CharacterHasGold_, 10_000_000L)
                .And(NextRollWillBe_, 0.02)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)7)
                .And(WearableShouldBeFixed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task HighRareItemUsesTheSameSuccessBand()
        {
            await new Spec("Rare 8 at +7 with roll 0.96 succeeds, as for any rarity")
                .Given(HighRareWearableAtUpgrade_, (byte)7)
                .And(MaterialsInInventory)
                .And(MoreCellaPowder)
                .And(CharacterHasGold_, 10_000_000L)
                .And(NextRollWillBe_, 0.96)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)8)
                .And(WearableShouldNotBeFixed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task HighRareProtectedFailureConsumesScrollButDoesNotLockTheItem()
        {
            await new Spec("Rare 8 protected failure at +7 consumes the scroll without locking the item")
                .Given(HighRareWearableAtUpgrade_, (byte)7)
                .And(MaterialsInInventory)
                .And(MoreCellaPowder)
                .And(CharacterHasGold_, 10_000_000L)
                .And(NextRollWillBe_, 0.50)
                .WhenAsync(ProtectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)7)
                .And(WearableShouldNotBeFixed)
                .And(ScrollShouldHaveBeenConsumed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UpgradeAboveFiveUsesFullGemInsteadOfSmallGem()
        {
            await new Spec("Upgrade at +5+ consumes the full-gem (1016), not the small-gem (1015)")
                .Given(WearableAtUpgrade_, (byte)5)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 1_000_000L)
                .And(NextRollWillBe_, 0.99)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)6)
                .And(SmallGemRemainingShouldBe_, (short)10) // unchanged
                .And(FullGemRemainingShouldBe_, (short)9)   // -1
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UpgradeFromSevenSucceedsOnlyInTheTopFivePercent()
        {
            await new Spec("At +7 a roll of 0.94 destroys the item")
                .Given(WearableAtUpgrade_, (byte)7)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 1_000_000L)
                .And(NextRollWillBe_, 0.94)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(SourceSlotShouldBeEmpty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UpgradeFromSevenSucceedsAtTheTop()
        {
            await new Spec("At +7 a roll of 0.96 upgrades the item to +8")
                .Given(WearableAtUpgrade_, (byte)7)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 1_000_000L)
                .And(NextRollWillBe_, 0.96)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)8)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemAtTheCapIsRefusedWithItsLine()
        {
            await new Spec("An item at the +13 cap is refused with its line and nothing is taken")
                .Given(WearableAtUpgrade_, (byte)13)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 1_000_000L)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(TheCenterShouldSay_, Game18NConstString.CanNotUpgraded)
                .And(TheUpgradeWindowShouldReset)
                .And(WearableUpgradeShouldBe_, (byte)13)
                .And(GoldShouldBe_, 1_000_000L)
                .ExecuteAsync();
        }

        private void TheCenterShouldSay_(Game18NConstString message) =>
            Assert.AreEqual(message, _result.OfType<MsgiPacket>().Single().Message);

        private void TheUpgradeWindowShouldReset() =>
            Assert.AreEqual(ShopEndPacketType.CloseSubWindow, _result.OfType<ShopEndPacket>().Single().Type);

        [TestMethod]
        public async Task AReinforcementAmuletUpgradesAFixedItemAndReleasesIt()
        {
            await new Spec("A fixed item is upgraded through a worn Amulet of Reinforcement, which spends a use")
                .Given(WearableAtUpgrade_, (byte)2)
                .And(WearableIsLocked)
                .And(ReinforcementAmuletWith_UsesIsWorn, 3)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 1_000_000L)
                .And(NextRollWillSucceed)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)3)
                .And(WearableShouldNotBeFixed)
                .And(TheAmuletShouldHave_UsesLeft, 2)
                .And(TheChatShouldSay_, Game18NConstString.AmuletReinforcingUsedFixedLevels)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheReinforcedEquipmentAmuletUpgradesFixedArmour()
        {
            await new Spec("A fixed armour is upgraded through a worn Amulet of Reinforced Equipment")
                .Given(WearableAtUpgrade_, (byte)2)
                .And(WearableIsLocked)
                .And(AmuletOf_With_UsesIsWorn, ItemEffectType.ArmorReinforcementAmulet, 2)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 1_000_000L)
                .And(NextRollWillSucceed)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)3)
                .And(WearableShouldNotBeFixed)
                .And(TheAmuletShouldHave_UsesLeft, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheFixedLevelWeaponAmuletDoesNotTakeArmour()
        {
            await new Spec("An Amulet for Improving Fixed-Level Weapons leaves a fixed armour refused")
                .Given(WearableAtUpgrade_, (byte)2)
                .And(WearableIsLocked)
                .And(AmuletOf_With_UsesIsWorn, ItemEffectType.WeaponReinforcementAmulet, 2)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 1_000_000L)
                .And(NextRollWillSucceed)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)2)
                .And(TheAmuletShouldHave_UsesLeft, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AReinforcementAmuletIsNotSpentOnAnItemThatIsNotFixed()
        {
            await new Spec("Upgrading an item that is not fixed leaves the amulet's uses alone")
                .Given(WearableAtUpgrade_, (byte)2)
                .And(ReinforcementAmuletWith_UsesIsWorn, 3)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 1_000_000L)
                .And(NextRollWillSucceed)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)3)
                .And(TheAmuletShouldHave_UsesLeft, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AReinforcementAmuletDisappearsWithItsLastUse()
        {
            await new Spec("A fixed item that stays fixed still spends the amulet's last use")
                .Given(WearableAtUpgrade_, (byte)5)
                .And(WearableIsLocked)
                .And(ReinforcementAmuletWith_UsesIsWorn, 1)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 1_000_000L)
                .And(NextRollWillBe_, 0.10)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(WearableShouldBeFixed)
                .And(NoAmuletShouldBeWorn)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FixedItemsCannotBeUpgraded()
        {
            await new Spec("A wearable with IsFixed=true is rejected upfront with a sayi + shop_end")
                .Given(WearableAtUpgrade_, (byte)2)
                .And(WearableIsLocked)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(GoldShouldBe_, 100_000L)
                .And(TwoRejectionPacketsShouldBeReturned)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ProtectedUpgradeWithoutScrollIsRejected()
        {
            await new Spec("Protected upgrade with no scroll in inventory rejects with InfoiPacket")
                .Given(WearableAtUpgrade_, (byte)0)
                .And(CellonAndGemInInventoryNoScroll)
                .And(CharacterHasGold_, 100_000L)
                .WhenAsync(ProtectedUpgradeIsExecuted)
                .Then(TheMissingIngredientsShouldBeReported)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEventScrollIsRefusedOnAnItemThatIsNotBound()
        {
            await new Spec("With only event scrolls, an item that is not bound is refused and nothing is spent")
                .Given(WearableAtUpgrade_, (byte)5)
                .And(CellonAndGemInInventoryNoScroll)
                .And(EventScrollsAreCarried)
                .And(CharacterHasGold_, 1_000_000L)
                .And(NextRollWillSucceed)
                .WhenAsync(ProtectedUpgradeIsExecuted)
                .Then(TheItemShouldHaveToBeBound)
                .And(WearableUpgradeShouldBe_, (byte)5)
                .And(ScrollsLeftShouldBe_, 0, 5)
                .And(CellonRemainingShouldBe_, (short)1000)
                .And(GoldShouldBe_, 1_000_000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEventScrollProtectsABoundItem()
        {
            await new Spec("An event scroll is spent on an item bound to the player")
                .Given(WearableAtUpgrade_, (byte)0)
                .And(TheItemIsBoundToThePlayer)
                .And(CellonAndGemInInventoryNoScroll)
                .And(EventScrollsAreCarried)
                .And(CharacterHasGold_, 1_000_000L)
                .And(NextRollWillSucceed)
                .WhenAsync(ProtectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)1)
                .And(ScrollsLeftShouldBe_, 0, 4)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemThatIsNotBoundSpendsTheOrdinaryScroll()
        {
            await new Spec("With both scrolls in the bag, an item that is not bound spends the ordinary one")
                .Given(WearableAtUpgrade_, (byte)0)
                .And(EventScrollsAreCarried)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 1_000_000L)
                .And(NextRollWillSucceed)
                .WhenAsync(ProtectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)1)
                .And(ScrollsLeftShouldBe_, 4, 5)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UpgradeFromTenUsesDimensionalForceAndShards()
        {
            await new Spec("At +10 a success spends Dimensional Force and a shard instead of a soul gem")
                .Given(WearableAtUpgrade_, (byte)10)
                .And(MaterialsInInventory)
                .And(MoreCellaPowder)
                .And(CharacterHasGold_, 10_000_000L)
                .And(NextRollWillBe_, 0.999)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)11)
                .And(FullGemRemainingShouldBe_, (short)10)
                .And(DimensionalForceRemainingShouldBe_, (short)6)
                .And(ShardRemainingShouldBe_, (short)9)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMissFromTenFillsThePityGauge()
        {
            await new Spec("At +10 a protected miss adds the success chance, out of 1000, to the gauge")
                .Given(WearableAtUpgrade_, (byte)10)
                .And(PityGaugeIs_, (short)100)
                .And(MaterialsInInventory)
                .And(MoreCellaPowder)
                .And(CharacterHasGold_, 10_000_000L)
                .And(NextRollWillBe_, 0.50)
                .WhenAsync(ProtectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)10)
                .And(PityGaugeShouldBe_, (short)105)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFullPityGaugeForcesTheNextUpgradeAndEmptiesIt()
        {
            await new Spec("A full gauge turns a failing roll into a success and resets the gauge")
                .Given(WearableAtUpgrade_, (byte)11)
                .And(PityGaugeIs_, (short)1000)
                .And(MaterialsInInventory)
                .And(MoreCellaPowder)
                .And(CharacterHasGold_, 10_000_000L)
                .And(NextRollWillBe_, 0.50)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)12)
                .And(PityGaugeShouldBe_, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMissBelowTenLeavesThePityGaugeEmpty()
        {
            await new Spec("Below +10 a protected miss does not fill the gauge")
                .Given(WearableAtUpgrade_, (byte)5)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 1_000_000L)
                .And(NextRollWillBe_, 0.50)
                .WhenAsync(ProtectedUpgradeIsExecuted)
                .Then(PityGaugeShouldBe_, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFairyCannotBeUpgraded()
        {
            await new Spec("A fairy sent to the upgrade window is left alone and nothing is charged")
                .Given(FairyAtUpgrade_, (byte)0)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillSucceed)
                .WhenAsync(UnprotectedUpgradeIsExecuted)
                .Then(WearableUpgradeShouldBe_, (byte)0)
                .And(CellonRemainingShouldBe_, (short)1000)
                .And(GoldShouldBe_, 100_000L)
                .ExecuteAsync();
        }

        // --- Givens ---

        private void FairyAtUpgrade_(byte upgrade) => PlaceWearable(upgrade, 0, EquipmentType.Fairy);

        private void PityGaugeIs_(short gauge) => ((WearableInstance)_wearable.ItemInstance).PityGauge = gauge;

        private void WearableAtUpgrade_(byte upgrade) => PlaceWearable(upgrade, 0);

        private void HighRareWearableAtUpgrade_(byte upgrade) => PlaceWearable(upgrade, 8);

        private void PlaceWearable(byte upgrade, sbyte rare, EquipmentType slot = EquipmentType.Armor)
        {
            var item = new Item { VNum = ArmorVNum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Armor, EquipmentSlot = slot };
            var wearable = new WearableInstance(item, new Mock<ILogger<WearableInstance>>().Object,
                World.LogLanguageLocalizer)
            {
                Upgrade = upgrade,
                Rare = rare,
            };
            _wearable = _session.Character.Hold(wearable, NoscorePocketType.Equipment, 0);
        }

        private void ReinforcementAmuletWith_UsesIsWorn(int uses) =>
            AmuletOf_With_UsesIsWorn(ItemEffectType.ReinforcementAmulet, uses);

        private void AmuletOf_With_UsesIsWorn(ItemEffectType effect, int uses)
        {
            var item = new Item
            {
                VNum = 284,
                Type = NoscorePocketType.Equipment,
                ItemType = ItemType.Fashion,
                EquipmentSlot = EquipmentType.Amulet,
                Effect = effect,
                EffectValue = 3,
            };
            _session.Character.Hold(new WearableInstance(item, new Mock<ILogger<WearableInstance>>().Object, World.LogLanguageLocalizer)
                {
                    DurabilityPoint = uses,
                }, NoscorePocketType.Wear, (short)EquipmentType.Amulet);
        }

        private InventoryItemInstance? WornAmulet() =>
            _session.Character.Inventory.LoadBySlotAndType(EquipmentType.Amulet, NoscorePocketType.Wear);

        private void TheAmuletShouldHave_UsesLeft(int uses) =>
            Assert.AreEqual(uses, WornAmulet().NotNull().ItemInstance.DurabilityPoint);

        private void NoAmuletShouldBeWorn() => Assert.IsNull(WornAmulet());

        private void TheChatShouldSay_(Game18NConstString message) =>
            Assert.AreEqual(message, _result.OfType<SayiPacket>().Single().Message);

        private void WearableIsLocked() =>
            ((WearableInstance)_wearable.ItemInstance).IsFixed = true;

        private void MaterialsInInventory()
        {
            AddStack(CellonVNum, 1000, slot: 0);
            AddStack(SmallGemVNum, 10, slot: 1);
            AddStack(FullGemVNum, 10, slot: 2);
            AddStack(ScrollVNum, 5, slot: 3);
            AddStack(DimensionalForceVNum, 10, slot: 4);
            AddStack(ShardVNum, 10, slot: 5);
        }

        private void EventScrollsAreCarried() =>
            _session.Character.Hold(new ItemInstance(new Item
            {
                VNum = EventScrollVNum, Type = NoscorePocketType.Main, Material = MaterialType.EquipmentProtectionScroll,
                OnlyForBoundItems = true,
            }) { Amount = 5 }, NoscorePocketType.Main, 7);

        private void TheItemIsBoundToThePlayer() => _wearable.ItemInstance.BoundCharacterId = _session.Character.CharacterId;

        private void MoreCellaPowder() => AddStack(CellonVNum, 2000, slot: 6);

        private void CellonAndGemInInventoryNoScroll()
        {
            AddStack(CellonVNum, 1000, slot: 0);
            AddStack(SmallGemVNum, 10, slot: 1);
        }

        private void AddStack(short vnum, short amount, short slot)
        {
            _session.Character.Hold(new ItemInstance(new Item { VNum = vnum, Type = NoscorePocketType.Main }) { Amount = amount },
                NoscorePocketType.Main, slot);
        }

        private void CharacterHasGold_(long gold) => _session.Character.Gold = gold;

        private void NextRollWillSucceed() => _random.Setup(r => r.NextDouble()).Returns(0.99);

        private void NextRollWillBe_(double roll) => _random.Setup(r => r.NextDouble()).Returns(roll);

        // --- Whens ---

        private async Task UnprotectedUpgradeIsExecuted() => _result = await _unprotected.ExecuteAsync(
            _session, BuildPacket(UpgradePacketType.UpgradeItem));

        private async Task ProtectedUpgradeIsExecuted() => _result = await _protected.ExecuteAsync(
            _session, BuildPacket(UpgradePacketType.UpgradeItemProtected));

        private static UpgradePacket BuildPacket(UpgradePacketType type) => new()
        {
            UpgradeType = type,
            InventoryType = PocketType.Equipment,
            Slot = 0,
        };

        // --- Thens ---

        private void WearableUpgradeShouldBe_(byte expected) =>
            Assert.AreEqual(expected, ((WearableInstance)_session.Character.Inventory
                .LoadBySlotAndType(0, NoscorePocketType.Equipment).NotNull().ItemInstance).Upgrade);

        private void WearableShouldBeFixed() =>
            Assert.AreEqual(true, ((WearableInstance)_session.Character.Inventory
                .LoadBySlotAndType(0, NoscorePocketType.Equipment).NotNull().ItemInstance).IsFixed);

        private void WearableShouldNotBeFixed() =>
            Assert.AreNotEqual(true, ((WearableInstance)_session.Character.Inventory
                .LoadBySlotAndType(0, NoscorePocketType.Equipment).NotNull().ItemInstance).IsFixed);

        private void SourceSlotShouldBeEmpty() =>
            Assert.IsNull(_session.Character.Inventory.LoadBySlotAndType(0, NoscorePocketType.Equipment));

        private void CellonRemainingShouldBe_(short expected) =>
            Assert.AreEqual(expected, _session.Character.Inventory.CountItem(CellonVNum));

        private void SmallGemRemainingShouldBe_(short expected) =>
            Assert.AreEqual(expected, _session.Character.Inventory.CountItem(SmallGemVNum));

        private void FullGemRemainingShouldBe_(short expected) =>
            Assert.AreEqual(expected, _session.Character.Inventory.CountItem(FullGemVNum));

        private void DimensionalForceRemainingShouldBe_(short expected) =>
            Assert.AreEqual(expected, _session.Character.Inventory.CountItem(DimensionalForceVNum));

        private void ShardRemainingShouldBe_(short expected) =>
            Assert.AreEqual(expected, _session.Character.Inventory.CountItem(ShardVNum));

        private void PityGaugeShouldBe_(short expected) =>
            Assert.AreEqual(expected, ((WearableInstance)_wearable.ItemInstance).PityGauge);

        private void TheItemShouldHaveToBeBound() =>
            Assert.AreEqual(Game18NConstString.CanOnlyBeUsedOnBoundItems, _result.OfType<MsgiPacket>().Single().Message);

        private void ScrollsLeftShouldBe_(int ordinary, int fromEvents)
        {
            Assert.AreEqual(ordinary, _session.Character.Inventory.CountItem(ScrollVNum));
            Assert.AreEqual(fromEvents, _session.Character.Inventory.CountItem(EventScrollVNum));
        }

        private void ScrollShouldHaveBeenConsumed() =>
            Assert.AreEqual(4, _session.Character.Inventory.CountItem(ScrollVNum));

        private void TheUpgradeShouldBeAnnouncedAt_(byte upgrade) =>
            _announcements.Verify(a => a.AnnounceAsync(_session, _wearable.ItemInstance, upgrade), Times.Once);

        private void NothingShouldBeAnnounced() => _announcements.VerifyNoOtherCalls();

        private void CharacterIsInFamily_(long familyId) =>
            _session.Character.Family = new Family { FamilyId = familyId, Name = "Upgraders" };

        private void FamilyHistoryShouldRecordTheItemAt_(byte upgrade) =>
            CollectionAssert.AreEqual(new object[] { 7L, FamilyLogType.ItemUpgraded, _session.Character.Name, ArmorVNum, upgrade },
                _familyEntries.Single());

        private void FamilyHistoryShouldBeUntouched() => Assert.AreEqual(0, _familyEntries.Count);

        private void GoldShouldBe_(long expected) => Assert.AreEqual(expected, _session.Character.Gold);

        private void PaymentSendsNoChatLine() => Assert.IsFalse(_session.LastPackets.OfType<SayPacket>().Any());

        private void NoPacketsShouldHaveBeenReturned() => Assert.AreEqual(0, _result?.Count ?? 0);

        private void TheMissingIngredientsShouldBeReported()
        {
            Assert.IsTrue(_result.OfType<InfoiPacket>().Any());
            Assert.IsTrue(_result.OfType<ShopEndPacket>().Any());
        }

        private void TwoRejectionPacketsShouldBeReturned() => Assert.AreEqual(2, _result?.Count ?? 0);

        private void TheUpgradeIsRecordedAs_(PlayerActionType type)
        {
            var recorded = World.RecordedActions().Single().Action;
            Assert.AreEqual(type, recorded.Type);
            Assert.AreEqual(UpgradePacketType.UpgradeItem, recorded.UpgradeKind);
        }
    }
}
