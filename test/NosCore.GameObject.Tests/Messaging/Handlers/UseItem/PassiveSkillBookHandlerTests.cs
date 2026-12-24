//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SkillService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class PassiveSkillBookHandlerTests
    {
        private const short BookSkill = 1234;
        private const byte BookLevel = 99;
        private TestWorld World;
        private ClientSession _session;
        private Mock<ISkillService> _skillService;
        private PassiveSkillBookHandler _handler;
        private InventoryItemInstance _book;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _skillService = World.Freeze<Mock<ISkillService>>();
            _handler = World.Create<PassiveSkillBookHandler>();
        }

        [TestMethod]
        public async Task ALearnedBookIsUsedUp()
        {
            PlaceBook(ItemEffectType.PassiveSkillBook);
            _skillService.Setup(s => s.LearnFromBookAsync(It.IsAny<PlayerComponentBundle>(), BookSkill, BookLevel)).ReturnsAsync(true);

            await UseAsync();

            _skillService.Verify(s => s.LearnFromBookAsync(It.IsAny<PlayerComponentBundle>(), BookSkill, BookLevel), Times.Once);
            Assert.AreEqual(0, BooksLeft());
        }

        [TestMethod]
        public async Task ABookThatCannotBeLearnedIsKept()
        {
            PlaceBook(ItemEffectType.PassiveSkillBook);
            _skillService.Setup(s => s.LearnFromBookAsync(It.IsAny<PlayerComponentBundle>(), BookSkill, BookLevel)).ReturnsAsync(false);

            await UseAsync();

            Assert.AreEqual(1, BooksLeft());
        }

        [TestMethod]
        public async Task AnItemWithoutTheBookEffectTeachesNothing()
        {
            PlaceBook(ItemEffectType.NoEffect);

            await UseAsync();

            _skillService.Verify(s => s.LearnFromBookAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<short>(), It.IsAny<byte>()), Times.Never);
            Assert.AreEqual(1, BooksLeft());
        }

        private void PlaceBook(ItemEffectType effect)
        {
            var book = new ItemInstance(new Item
            {
                VNum = 1, Type = NoscorePocketType.Main, ItemType = ItemType.Special, Effect = effect, EffectValue = BookSkill, LevelMinimum = BookLevel,
            })
            {
                Amount = 1,
            };
            _book = _session.Character.Hold(book, NoscorePocketType.Main, 0);
        }

        private int BooksLeft() => _session.Character.Inventory.CountItem(_book.ItemInstance.ItemVNum);

        private Task UseAsync() =>
            _handler.HandleRoutedAsync(ItemUse.By(_session, _book));
    }
}
