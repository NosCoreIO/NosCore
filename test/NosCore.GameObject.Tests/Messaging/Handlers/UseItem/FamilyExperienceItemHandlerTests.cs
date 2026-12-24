//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SaveService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class FamilyExperienceItemHandlerTests
    {
        private const short ItemVNum = 13869;
        private TestWorld World;
        private ClientSession _session;
        private InventoryItemInstance _item;
        private Mock<IFamilyContributionService> _contributions;
        private int? _storedItems;
        private int? _storedWhenEarned;
        private bool _earns = true;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _contributions = World.Freeze<Mock<IFamilyContributionService>>();
            _contributions.Setup(c => c.ExperienceEarnedAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<bool>()))
                .ReturnsAsync(() =>
                {
                    _storedWhenEarned = _storedItems;
                    return _earns;
                });
            World.UseReal<IItemDeliveryService, ItemDeliveryService>();
            World.Freeze<Mock<ISaveService>>().Setup(s => s.SaveAsync(_session)).ReturnsAsync(() =>
            {
                _storedItems = ItemsLeft;
                return true;
            });
            World.UseReal<IBagTransferService, BagTransferService>();
            _item = _session.Character.Hold(new ItemInstance(new Item
            {
                VNum = ItemVNum, Type = NoscorePocketType.Main, ItemType = ItemType.Special, Effect = ItemEffectType.FamilyExperience,
                EffectValue = 1_000_000,
            }) { Amount = 1 }, NoscorePocketType.Main, 0);
        }

        [TestMethod]
        public async Task TheFamilyReceivesTheExperience()
        {
            await new Spec("A family member's item gives the family its experience and is used up")
                .Given(TheCharacterIsInAFamily)
                .WhenAsync(UsingTheItem)
                .Then(TheFamilyShouldHaveEarned_Times, 1)
                .And(ItemsLeftShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheUsedItemIsStoredBeforeTheFamilyEarns()
        {
            await new Spec("A server that stops right after the family earned does not give the item back")
                .Given(TheCharacterIsInAFamily)
                .WhenAsync(UsingTheItem)
                .Then(TheItemsStoredWhenTheFamilyEarnedShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFamilyThatCannotEarnLeavesTheItem()
        {
            await new Spec("An item the family gets nothing from stays in the bag")
                .Given(TheCharacterIsInAFamily)
                .And(TheFamilyCannotEarn)
                .WhenAsync(UsingTheItem)
                .Then(ItemsLeftShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WithoutAFamilyTheItemIsKept()
        {
            await new Spec("A character without a family keeps the item")
                .WhenAsync(UsingTheItem)
                .Then(TheFamilyShouldHaveEarned_Times, 0)
                .And(ItemsLeftShouldBe_, 1)
                .ExecuteAsync();
        }

        private void TheCharacterIsInAFamily() => _session.Character.Family = new Family { FamilyId = 7, Name = "Testers" };

        private void TheFamilyCannotEarn() => _earns = false;

        private Task UsingTheItem() => World.Create<FamilyExperienceItemHandler>().HandleRoutedAsync(ItemUse.By(_session, _item));

        private void TheFamilyShouldHaveEarned_Times(int times)
        {
            var characterId = _session.Character.CharacterId;
            _contributions.Verify(c => c.ExperienceEarnedAsync(7, characterId, It.IsAny<string>(), 1_000_000, false), Times.Exactly(times));
        }

        private void TheItemsStoredWhenTheFamilyEarnedShouldBe_(int stored) => Assert.AreEqual(stored, _storedWhenEarned);

        private void ItemsLeftShouldBe_(int left) => Assert.AreEqual(left, ItemsLeft);

        private int ItemsLeft => _session.Character.Inventory.CountItem(ItemVNum);
    }
}
