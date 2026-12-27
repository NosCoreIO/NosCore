//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.ServerPackets.Shop;
using NosCore.Algorithm.SumService;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using DbItemInstance = NosCore.Database.Entities.ItemInstance;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Tests.Services.UpgradeService
{
    [TestClass]
    public class SumUpgradeOperationTests
    {
        private TestWorld World;
        private const short ArmorVNum = 1;
        private const short SandVNum = 1027;

        private ClientSession _session;
        private Mock<IRandomProvider> _random;
        private SumUpgradeOperationBase _operation;
        private InventoryItemInstance _source;
        private InventoryItemInstance _target;
        private IReadOnlyList<IPacket> _result;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _random = World.Freeze<Mock<IRandomProvider>>();
            World.Inject(UpgradeMaterials.Catalog());
            World.Inject<ISumService>(new SumService());
            _operation = World.Create<SumUpgradeOperation>();
        }

        [TestMethod]
        public async Task SuccessUpgradesSourceAndConsumesTargetAndSandAndGold()
        {
            await new Spec("Successful sum upgrades source, consumes target, sand and gold")
                .Given(SourceAndTargetWearablesArePlaced)
                .And(EnoughSandIsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillSucceed)
                .WhenAsync(SumIsExecuted)
                .Then(SourceUpgradeShouldBe_, (byte)1)
                .And(TargetSlotShouldBeEmpty)
                .And(SandShouldHaveBeenConsumed_, (short)5)
                .And(GoldShouldBe_, 98_500L)
                .And(TheSuccessEffectShouldPlayOnTheCharacter)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FailureDestroysSourceAndConsumesTargetAndChargesCosts()
        {
            // Combined level 2 succeeds 85% of the time, so a 0.95 roll fails; it costs that level's gold and sand.
            await new Spec("Failed sum destroys source, consumes target, still charges the combined level's costs")
                .Given(SourceAtUpgrade_AndTargetAtUpgrade_, (byte)1, (byte)1)
                .And(EnoughSandIsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillFail)
                .WhenAsync(SumIsExecuted)
                .Then(SourceSlotShouldBeEmpty)
                .And(TargetSlotShouldBeEmpty)
                .And(SandShouldHaveBeenConsumed_, (short)15)
                .And(GoldShouldBe_, 94_000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABlessedScrollMakesTheCombinationCertain()
        {
            await new Spec("A roll that would destroy the pair combines it for one blessed scroll")
                .Given(SourceAtUpgrade_AndTargetAtUpgrade_, (byte)1, (byte)1)
                .And(EnoughSandIsInInventory)
                .And(ABlessedScrollIsCarried)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillFail)
                .WhenAsync(SumIsExecuted)
                .Then(SourceUpgradeShouldBe_, (byte)3)
                .And(TargetSlotShouldBeEmpty)
                .And(NoBlessedScrollShouldBeLeft)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheBlessedCombinationNeedsItsScroll()
        {
            await new Spec("Without a blessed scroll the pair is left alone")
                .Given(SourceAtUpgrade_AndTargetAtUpgrade_, (byte)1, (byte)1)
                .And(EnoughSandIsInInventory)
                .And(TheBlessedWindowIsUsed)
                .And(CharacterHasGold_, 100_000L)
                .WhenAsync(SumIsExecuted)
                .Then(SourceUpgradeShouldBe_, (byte)1)
                .And(GoldShouldBe_, 100_000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ArmorPairIsRejectedSilentlyBecauseSumIsRestrictedToBootsAndGloves()
        {
            await new Spec("Armor + Armor sum is rejected (slot must be Boots or Gloves)")
                .Given(SourceAndTargetArmorWearablesArePlaced)
                .And(EnoughSandIsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .WhenAsync(SumIsExecuted)
                .Then(NoPacketsShouldHaveBeenReturned)
                .And(GoldShouldBe_, 100_000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BootsPlusGlovesIsRejectedSilentlyBecauseSlotsMustMatch()
        {
            await new Spec("Boots + Gloves sum is rejected (slot must match)")
                .Given(SourceBootsAndTargetGlovesArePlaced)
                .And(EnoughSandIsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .WhenAsync(SumIsExecuted)
                .Then(NoPacketsShouldHaveBeenReturned)
                .And(GoldShouldBe_, 100_000L)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(true, true, true)]
        [DataRow(true, false, false)]
        [DataRow(false, false, true)]
        public async Task GlovesThatCombineOnlyWithThemselvesRefuseAnotherPair(bool special, bool sameItem, bool combines)
        {
            await new Spec("A pair the client describes as only combining with the same item takes no other one")
                .Given(APairThatIsSpecial_AndTheSameItem_, special, sameItem)
                .And(EnoughSandIsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillSucceed)
                .WhenAsync(SumIsExecuted)
                .Then(ThePairShouldHaveCombined_, combines)
                .ExecuteAsync();
        }

        private void APairThatIsSpecial_AndTheSameItem_(bool special, bool sameItem)
        {
            SourceAtUpgrade_AndTargetAtUpgrade_(0, 0);
            _source.ItemInstance.Item.CombinesOnlyWithItself = special;
            if (!sameItem)
            {
                _target.ItemInstance.ItemVNum = ArmorVNum + 1;
            }
        }

        private void ThePairShouldHaveCombined_(bool combined)
        {
            Assert.AreEqual(combined ? 98_500L : 100_000L, _session.Character.Gold);
            Assert.AreEqual(combined ? 1 : 2, _session.Character.Inventory.Values.Count(s => s.Type == NoscorePocketType.Equipment));
            Assert.AreEqual(combined ? 0 : 1, _result.OfType<MsgiPacket>().Count(s => s.Message == Game18NConstString.CantBeUsed));
        }

        [TestMethod]
        public async Task SumOfLevelSixIsRejectedWithoutCharging()
        {
            await new Spec("Combined upgrade level 6+ is rejected with no inventory or gold change")
                .Given(SourceAtUpgrade_AndTargetAtUpgrade_, (byte)3, (byte)3)
                .And(EnoughSandIsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .WhenAsync(SumIsExecuted)
                .Then(NoPacketsShouldHaveBeenReturned)
                .And(GoldShouldBe_, 100_000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task InsufficientGoldEmitsRejectionAndKeepsInventoryIntact()
        {
            await new Spec("Insufficient gold emits InfoiPacket and leaves items intact")
                .Given(SourceAndTargetWearablesArePlaced)
                .And(EnoughSandIsInInventory)
                .And(CharacterHasGold_, 100L)
                .WhenAsync(SumIsExecuted)
                .Then(TheMissingIngredientsShouldBeReported)
                .And(SourceSlotShouldStillHoldOriginalSourceItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task InsufficientSandEmitsRejection()
        {
            await new Spec("Insufficient sand emits InfoiPacket and leaves items intact")
                .Given(SourceAndTargetWearablesArePlaced)
                .And(CharacterHasGold_, 100_000L)
                .WhenAsync(SumIsExecuted)
                .Then(TheMissingIngredientsShouldBeReported)
                .And(SourceSlotShouldStillHoldOriginalSourceItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SuccessAddsBothTargetInstanceAndTargetBaseItemResistance()
        {
            await new Spec("Sum success adds target.FireResistance + target.Item.FireResistance onto source")
                .Given(TargetWithInstanceResistance_AndBaseItemResistance_, (short)3, (short)5)
                .And(EnoughSandIsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillSucceed)
                .WhenAsync(SumIsExecuted)
                .Then(SourceUpgradeShouldBe_, (byte)1)
                .And(SourceFireResistanceShouldBe_, (short)8)
                .ExecuteAsync();
        }

        // --- Givens ---

        private void SourceAndTargetWearablesArePlaced()
        {
            SourceAtUpgrade_AndTargetAtUpgrade_(0, 0);
        }

        private void SourceAtUpgrade_AndTargetAtUpgrade_(byte sourceUpgrade, byte targetUpgrade)
        {
            var inv = _session.Character.Inventory;
            _source = MakeWearableInstance(slot: 0, ArmorVNum, upgrade: sourceUpgrade, EquipmentType.Boots);
            _target = MakeWearableInstance(slot: 1, ArmorVNum, upgrade: targetUpgrade, EquipmentType.Boots);
            inv[_source.ItemInstanceId] = _source;
            inv[_target.ItemInstanceId] = _target;
        }

        private void SourceAndTargetArmorWearablesArePlaced()
        {
            var inv = _session.Character.Inventory;
            _source = MakeWearableInstance(slot: 0, ArmorVNum, upgrade: 0, EquipmentType.Armor);
            _target = MakeWearableInstance(slot: 1, ArmorVNum, upgrade: 0, EquipmentType.Armor);
            inv[_source.ItemInstanceId] = _source;
            inv[_target.ItemInstanceId] = _target;
        }

        private void SourceBootsAndTargetGlovesArePlaced()
        {
            var inv = _session.Character.Inventory;
            _source = MakeWearableInstance(slot: 0, ArmorVNum, upgrade: 0, EquipmentType.Boots);
            _target = MakeWearableInstance(slot: 1, ArmorVNum, upgrade: 0, EquipmentType.Gloves);
            inv[_source.ItemInstanceId] = _source;
            inv[_target.ItemInstanceId] = _target;
        }

        private void TargetWithInstanceResistance_AndBaseItemResistance_(short instance, short baseItem)
        {
            var inv = _session.Character.Inventory;
            _source = MakeWearableInstance(slot: 0, ArmorVNum, upgrade: 0, EquipmentType.Boots);
            _target = MakeWearableInstance(slot: 1, ArmorVNum, upgrade: 0, EquipmentType.Boots);
            ((WearableInstance)_target.ItemInstance).FireResistance = instance;
            ((WearableInstance)_target.ItemInstance).Item.FireResistance = baseItem;
            inv[_source.ItemInstanceId] = _source;
            inv[_target.ItemInstanceId] = _target;
        }

        private void TheBlessedWindowIsUsed() => _operation = World.Create<BlessedSumUpgradeOperation>();

        private void ABlessedScrollIsCarried()
        {
            TheBlessedWindowIsUsed();
            _session.Character.Hold(new ItemInstance(new Item
            {
                VNum = UpgradeMaterials.VNum(MaterialType.BlessedResistanceScroll), Type = NoscorePocketType.Main,
            }) { Amount = 1 }, NoscorePocketType.Main, 5);
        }

        private void NoBlessedScrollShouldBeLeft() => Assert.AreEqual(0,
            _session.Character.Inventory.CountItem(UpgradeMaterials.VNum(MaterialType.BlessedResistanceScroll)));

        private void EnoughSandIsInInventory()
        {
            _session.Character.Hold(new ItemInstance(new Item { VNum = SandVNum, Type = NoscorePocketType.Main }) { Amount = 99 },
                NoscorePocketType.Main, 0);
        }

        private void CharacterHasGold_(long gold) => _session.Character.Gold = gold;

        private void NextRollWillSucceed() => _random.Setup(r => r.NextDouble()).Returns(0.0);

        private void NextRollWillFail() => _random.Setup(r => r.NextDouble()).Returns(0.99);

        // --- Whens ---

        private async Task SumIsExecuted()
        {
            _result = await _operation.ExecuteAsync(_session, new UpgradePacket
            {
                UpgradeType = UpgradePacketType.SumResistance,
                InventoryType = PocketType.Equipment,
                Slot = 0,
                InventoryType2 = PocketType.Equipment,
                Slot2 = 1,
            });
        }

        // --- Thens ---

        private void SourceUpgradeShouldBe_(byte expected) =>
            Assert.AreEqual(expected, ((WearableInstance)_session.Character.Inventory
                .LoadBySlotAndType(0, NoscorePocketType.Equipment).NotNull().ItemInstance).Upgrade);

        private void SourceFireResistanceShouldBe_(short expected) =>
            Assert.AreEqual(expected, ((WearableInstance)_session.Character.Inventory
                .LoadBySlotAndType(0, NoscorePocketType.Equipment).NotNull().ItemInstance).FireResistance);

        private void TargetSlotShouldBeEmpty() =>
            Assert.IsNull(_session.Character.Inventory.LoadBySlotAndType(1, NoscorePocketType.Equipment));

        private void SourceSlotShouldBeEmpty() =>
            Assert.IsNull(_session.Character.Inventory.LoadBySlotAndType(0, NoscorePocketType.Equipment));

        private void SourceSlotShouldStillHoldOriginalSourceItem() =>
            Assert.AreEqual(_source.ItemInstanceId,
                _session.Character.Inventory
                    .LoadBySlotAndType(0, NoscorePocketType.Equipment)?.ItemInstanceId);

        private void SandShouldHaveBeenConsumed() => SandShouldHaveBeenConsumed_(1);

        private void SandShouldHaveBeenConsumed_(short amount) =>
            Assert.AreEqual(99 - amount, _session.Character.Inventory.CountItem(SandVNum));

        private void GoldShouldBe_(long expected) => Assert.AreEqual(expected, _session.Character.Gold);

        private void TheSuccessEffectShouldPlayOnTheCharacter() =>
            PacketAssert.AreEqual(new GuriPacket
            {
                Type = GuriPacketType.AfterSumming, Argument = 1, EntityId = _session.Character.CharacterId, Value = 1324, SecondValue = 0
            }, _result.OfType<GuriPacket>().Single());

        private void NoPacketsShouldHaveBeenReturned() => Assert.AreEqual(0, _result?.Count ?? 0);

        private void TheMissingIngredientsShouldBeReported()
        {
            Assert.IsTrue(_result.OfType<InfoiPacket>().Any());
            Assert.IsTrue(_result.OfType<ShopEndPacket>().Any());
        }

        // --- Helpers ---

        private InventoryItemInstance MakeWearableInstance(short slot, short vnum, byte upgrade,
            EquipmentType equipmentSlot)
        {
            var item = new Item
            {
                VNum = vnum,
                Type = NoscorePocketType.Equipment,
                ItemType = ItemType.Armor,
                EquipmentSlot = equipmentSlot,
            };
            var wearable = new WearableInstance(item, new Mock<ILogger<WearableInstance>>().Object,
                World.LogLanguageLocalizer)
            {
                Upgrade = upgrade,
            };
            var inv = InventoryItemInstance.Create(wearable, _session.Character.CharacterId);
            inv.Slot = slot;
            inv.Type = NoscorePocketType.Equipment;
            return inv;
        }

        // Tiny stand-in so we don't need the full ItemGenerationService just to put a stack of sand in inventory.
    }
}
