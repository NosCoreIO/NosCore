//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.Tests.Shared;
using SpecLight;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Tests.Services.InventoryService
{
    [TestClass]
    public class InventoryServiceLogTests
    {
        private TestWorld World;
        private Mock<ILogger<GameObject.Services.InventoryService.InventoryService>> _logger;
        private readonly GameObject.Services.InventoryService.Inventory _items = new();
        private IInventoryService _service;
        private IInventoryMoveService _moves;
        private Mock<ILogger<InventoryMoveService>> _moveLogger;
        private InventoryHolder _holder => new(_items, []);

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _logger = World.Freeze<Mock<ILogger<GameObject.Services.InventoryService.InventoryService>>>();
            _moveLogger = World.Freeze<Mock<ILogger<InventoryMoveService>>>();
            _service = World.Create<GameObject.Services.InventoryService.InventoryService>();
            _moves = World.Create<InventoryMoveService>();
        }

        [TestMethod]
        public void ARefusedMoveIsLoggedUnderItsKey()
        {
            new Spec("Moving an item onto its own slot is refused and logged with the key's event id")
                .When(MovingSlot_OntoItself, (short)3)
                .Then(TheMoveLogCarriesTheIdOf_, LogLanguageKey.ITEM_MOVED_ONTO_ITSELF)
                .Execute();
        }

        [TestMethod]
        public void RemovingFromAnEmptySlotIsLoggedUnderItsKey()
        {
            new Spec("Removing from an empty slot is logged with the key's event id")
                .When(RemovingFromEmptySlot_, (short)7)
                .Then(TheLogCarriesTheIdOf_, LogLanguageKey.INVENTORY_SLOT_EMPTY)
                .Execute();
        }

        private void MovingSlot_OntoItself(short slot) =>
            Assert.IsNull(_moves.MoveInPocket(_holder, slot, NoscorePocketType.Equipment, NoscorePocketType.Equipment, slot, false));

        private void RemovingFromEmptySlot_(short slot) =>
            Assert.IsNull(_service.DeleteFromTypeAndSlot(_holder, NoscorePocketType.Main, slot));

        private void TheMoveLogCarriesTheIdOf_(LogLanguageKey key) => Logged(_moveLogger, key);

        private void TheLogCarriesTheIdOf_(LogLanguageKey key) => Logged(_logger, key);

        private static void Logged<T>(Mock<ILogger<T>> logger, LogLanguageKey key) =>
            logger.Verify(l => l.Log(LogLevel.Warning, LogEventIds.For(key.ToString()), It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }
}
