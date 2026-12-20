//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.InventoryService
{
    [TestClass]
    public class InventoryServiceRefusalTests
    {
        private TestWorld World;
        private Mock<ILogger<GameObject.Services.InventoryService.InventoryService>> _logger;
        private GameObject.Services.InventoryService.InventoryService _inventory;
        private IItemGenerationService _items;
        private InventoryItemInstance _first;
        private InventoryItemInstance _second;
        private List<InventoryItemInstance>? _added;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _logger = World.Freeze<Mock<ILogger<GameObject.Services.InventoryService.InventoryService>>>();
            _inventory = World.Create<GameObject.Services.InventoryService.InventoryService>();
            _items = World.GenerateItemProvider();
        }

        [TestMethod]
        public void TwoItemsInOneWornSlotLeaveThatSlotEmpty()
        {
            new Spec("Two items recorded in the same worn slot are both ignored and the clash is logged")
                .Given(TwoWeaponsAreRecordedInWornSlot_, (short)0)
                .Then(WornSlot_ReadsAsEmpty, (short)0)
                .And(TheLogCarriesTheIdOf_, LogLanguageKey.INVENTORY_SLOT_HOLDS_SEVERAL_ITEMS)
                .Execute();
        }

        [TestMethod]
        public void ASlotHoldingTwoItemsIsReadAsEmpty()
        {
            new Spec("Looking up a slot that holds two items returns nothing and logs the clash")
                .Given(TwoWeaponsAreRecordedInWornSlot_, (short)3)
                .Then(LookingUpWornSlot_FindsNothing, (short)3)
                .And(TheLogCarriesTheIdOf_, LogLanguageKey.INVENTORY_SLOT_HOLDS_SEVERAL_ITEMS)
                .Execute();
        }

        [TestMethod]
        public void TheSameItemCannotBeAddedTwice()
        {
            new Spec("Adding an item that is already held is refused and logged")
                .Given(AWeaponIsHeld)
                .When(AddingTheSameWeaponAgain)
                .Then(NothingIsAdded)
                .And(TheInventoryHolds_Items, 1)
                .And(TheLogCarriesTheIdOf_, LogLanguageKey.ITEM_ALREADY_IN_INVENTORY)
                .Execute();
        }

        [TestMethod]
        public void AnEmptyStackIsNotAdded()
        {
            new Spec("A stack of zero is refused")
                .When(AddingAStackOf_, (short)0)
                .Then(NothingIsAdded)
                .And(TheInventoryHolds_Items, 0)
                .Execute();
        }

        [TestMethod]
        public void TheSpecialistPocketRefusesAnythingButASpecialistCard()
        {
            new Spec("A weapon put in the specialist pocket is refused and logged")
                .When(AddingAWeaponTo_, NoscorePocketType.Specialist)
                .Then(NothingIsAdded)
                .And(TheLogCarriesTheIdOf_, LogLanguageKey.SPECIALIST_POCKET_REFUSED_ITEM)
                .Execute();
        }

        [TestMethod]
        public void TheEquipmentPocketRefusesAnUsableItem()
        {
            new Spec("A plain stackable item put in the equipment pocket is refused and logged")
                .When(AddingAStackTo_, NoscorePocketType.Equipment)
                .Then(NothingIsAdded)
                .And(TheLogCarriesTheIdOf_, LogLanguageKey.EQUIPMENT_POCKET_REFUSED_ITEM)
                .Execute();
        }

        [TestMethod]
        public void RemovingAnUnknownItemIsLogged()
        {
            new Spec("Removing an amount from an item that is not held returns nothing and logs it")
                .When(RemovingFromAnUnknownItem)
                .Then(TheLogCarriesTheIdOf_, LogLanguageKey.INVENTORY_ITEM_NOT_FOUND)
                .Execute();
        }

        [TestMethod]
        public void RemovingNothingLeavesTheStackAlone()
        {
            new Spec("Removing an amount of zero changes nothing")
                .Given(AStackOf_IsHeld, (short)5)
                .When(RemovingAnAmountOf_, (short)0)
                .Then(TheStackStillHolds_, (short)5)
                .Execute();
        }

        [TestMethod]
        public void DeletingByIdTakesTheItemOut()
        {
            new Spec("Deleting a held item by its id removes it and leaves nothing behind in its place")
                .Given(AWeaponIsHeld)
                .When(DeletingTheWeaponById)
                .Then(TheInventoryHolds_Items, 0)
                .Execute();
        }

        [TestMethod]
        public void AddingAnIdTwiceThroughTheDictionaryThrows()
        {
            new Spec("The dictionary view refuses a key it already holds")
                .Given(AWeaponIsHeld)
                .Then(AddingItsIdAgainThroughTheDictionaryThrows)
                .Execute();
        }

        private InventoryItemInstance Weapon(NoscorePocketType type, short slot)
        {
            var item = InventoryItemInstance.Create(_items.Create(1), 0);
            item.Type = type;
            item.Slot = slot;
            return item;
        }

        private void TwoWeaponsAreRecordedInWornSlot_(short slot)
        {
            IDictionary<Guid, InventoryItemInstance> view = _inventory;
            _first = Weapon(NoscorePocketType.Wear, slot);
            _second = Weapon(NoscorePocketType.Wear, slot);
            view.Add(_first.ItemInstanceId, _first);
            view.Add(_second.ItemInstanceId, _second);
        }

        private void AWeaponIsHeld()
        {
            _first = InventoryItemInstance.Create(_items.Create(1), 0);
            Assert.IsNotNull(_inventory.AddItemToPocket(_first));
        }

        private void AStackOf_IsHeld(short amount)
        {
            _first = InventoryItemInstance.Create(_items.Create(1012, amount), 0);
            Assert.IsNotNull(_inventory.AddItemToPocket(_first));
        }

        private void AddingTheSameWeaponAgain() => _added = _inventory.AddItemToPocket(_first);

        private void AddingAStackOf_(short amount) =>
            _added = _inventory.AddItemToPocket(InventoryItemInstance.Create(_items.Create(1012, amount), 0));

        private void AddingAWeaponTo_(NoscorePocketType type) =>
            _added = _inventory.AddItemToPocket(InventoryItemInstance.Create(_items.Create(1), 0), type, 0);

        private void AddingAStackTo_(NoscorePocketType type) =>
            _added = _inventory.AddItemToPocket(InventoryItemInstance.Create(_items.Create(1012, 1), 0), type, 0);

        private void RemovingFromAnUnknownItem() =>
            Assert.IsNull(_inventory.RemoveItemAmountFromInventory(1, Guid.NewGuid()));

        private void RemovingAnAmountOf_(short amount) =>
            Assert.IsNull(_inventory.RemoveItemAmountFromInventory(amount, _first.ItemInstanceId));

        private void DeletingTheWeaponById() => Assert.IsNull(_inventory.DeleteById(_first.ItemInstanceId));

        private void AddingItsIdAgainThroughTheDictionaryThrows()
        {
            IDictionary<Guid, InventoryItemInstance> view = _inventory;
            Assert.ThrowsExactly<ArgumentException>(() => view.Add(_first.ItemInstanceId, _first));
        }

        private void WornSlot_ReadsAsEmpty(short slot) => Assert.IsNull(_inventory.LoadWornBySlot()[slot]);

        private void LookingUpWornSlot_FindsNothing(short slot) =>
            Assert.IsNull(_inventory.LoadBySlotAndType(slot, NoscorePocketType.Wear));

        private void NothingIsAdded() => Assert.IsNull(_added);

        private void TheInventoryHolds_Items(int count) => Assert.AreEqual(count, _inventory.Count);

        private void TheStackStillHolds_(short amount) => Assert.AreEqual(amount, _first.ItemInstance.Amount);

        private void TheLogCarriesTheIdOf_(LogLanguageKey key) =>
            _logger.Verify(l => l.Log(LogLevel.Error, LogEventIds.For(key.ToString()), It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }
}
