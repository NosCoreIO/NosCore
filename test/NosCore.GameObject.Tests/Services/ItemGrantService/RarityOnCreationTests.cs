//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.RarityPointService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.ItemGrantService
{
    [TestClass]
    public class RarityOnCreationTests
    {
        private const sbyte Rarity = 5;
        private readonly Mock<ILoggerFactory> _loggers = new();
        private GameObject.Services.ItemGenerationService.ItemGenerationService _items;

        [TestInitialize]
        public async Task SetupAsync()
        {
            var world = await TestWorld.CreateAsync();
            _loggers.Setup(l => l.CreateLogger(It.IsAny<string>())).Returns(NullLogger.Instance);
            _items = new(new ItemCatalog([
                    new Item { VNum = 1, Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon, EquipmentSlot = EquipmentType.MainWeapon, LevelMinimum = 80 },
                    new Item { VNum = 2, Type = NoscorePocketType.Equipment, ItemType = ItemType.Jewelery, EquipmentSlot = EquipmentType.Ring, LevelMinimum = 80 },
                ]), _loggers.Object, world.LogLanguageLocalizer, new RarityPointService(), new RandomProvider(), [],
                world.Create<IChampionOptionService>());
        }

        [TestMethod]
        public void AWeaponSpendsThePointsOfItsRarity()
        {
            var weapon = (WearableInstance)_items.Create(1, 1, Rarity);

            Assert.AreNotEqual(0, (weapon.DamageMinimum ?? 0) + (weapon.HitRate ?? 0));
        }

        [TestMethod]
        public void AnAccessoryShowsItsRarityAndLogsNoError()
        {
            var logger = new Mock<ILogger>();
            _loggers.Setup(l => l.CreateLogger(It.IsAny<string>())).Returns(logger.Object);

            var ring = _items.Create(2, 1, Rarity);

            Assert.AreEqual((short)Rarity, ring.Rare);
            logger.Verify(l => l.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), null,
                It.IsAny<System.Func<It.IsAnyType, System.Exception?, string>>()), Times.Never);
        }
    }
}
