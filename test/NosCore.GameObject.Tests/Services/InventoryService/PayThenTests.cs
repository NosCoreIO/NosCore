//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SaveService;
using NosCore.Tests.Shared;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.InventoryService
{
    [TestClass]
    public class PayThenTests
    {
        private const short LetterVNum = 1982;

        private Mock<ISaveService> _saves;
        private IBagTransferService _bag;
        private ClientSession _session;
        private InventoryItemInstance _letters;
        private (long Gold, int Letters)? _stored;

        [TestInitialize]
        public async Task SetupAsync()
        {
            var world = await TestWorld.CreateAsync();
            world.UseReal<IItemDeliveryService, ItemDeliveryService>();
            _saves = world.Freeze<Mock<ISaveService>>();
            world.UseReal<IBagTransferService, BagTransferService>();
            _bag = world.Create<IBagTransferService>();
            _session = await world.CreateSessionAsync();
            _session.Character.Gold = 1000;
            _letters = _session.Character.Hold(new ItemInstance(new Item { VNum = LetterVNum, Type = NoscorePocketType.Etc }) { Amount = 2 },
                NoscorePocketType.Etc, 0);
            _saves.Setup(s => s.SaveAsync(_session)).ReturnsAsync(() =>
            {
                _stored = Held;
                return true;
            });
        }

        [TestMethod]
        public async Task ThePaymentIsStoredBeforeThePurchaseIsMade()
        {
            (long, int)? storedWhenBuying = null;

            Assert.IsTrue(await PayAsync(() =>
            {
                storedWhenBuying = _stored;
                return Task.FromResult(true);
            }));

            Assert.AreEqual((600L, 1), storedWhenBuying);
            Assert.AreEqual((600L, 1), Held);
        }

        [TestMethod]
        [Timeout(10_000)]
        public async Task TheMapGoesOnWhileThePaymentIsStored()
        {
            var map = _session.Character.MapInstance.Executor;
            _saves.Setup(s => s.SaveAsync(_session)).Returns(async () =>
            {
                Task otherWork;
                using (ExecutionContext.SuppressFlow())
                {
                    otherWork = Task.Run(() => map.RunAsync(() => Task.CompletedTask));
                }

                await otherWork;
                return true;
            });

            var bought = false;
            await map.RunHandlerAsync(async () => bought = await PayAsync(() => Task.FromResult(true)));

            Assert.IsTrue(bought);
        }

        [TestMethod]
        public async Task ARefusedPurchaseGivesThePaymentBackAndStoresIt()
        {
            Assert.IsFalse(await PayAsync(() => Task.FromResult(false)));

            Assert.AreEqual((1000L, 2), Held);
            Assert.AreEqual((1000L, 2), _stored);
        }

        [TestMethod]
        public async Task APurchaseThatFailsGivesThePaymentBack()
        {
            await Assert.ThrowsExactlyAsync<TimeoutException>(() => PayAsync(() => throw new TimeoutException()));

            Assert.AreEqual((1000L, 2), Held);
        }

        [TestMethod]
        public async Task NothingIsBoughtWhenThePaymentCannotBeStored()
        {
            _saves.Setup(s => s.SaveAsync(_session)).ReturnsAsync(false);

            await NothingIsBoughtAsync();
        }

        [TestMethod]
        public async Task NothingIsTakenFromAPlayerWithTooLittleGold()
        {
            _session.Character.Gold = 399;

            await NothingIsBoughtAsync();
        }

        private (long Gold, int Letters) Held => (_session.Character.Gold, _session.Character.Inventory.CountItem(LetterVNum));

        private Task<bool> PayAsync(Func<Task<bool>> buy) => _bag.PayThenAsync(_session, new Payment(400, _letters), buy);

        private async Task NothingIsBoughtAsync()
        {
            var before = Held;
            var asked = false;

            Assert.IsFalse(await PayAsync(() =>
            {
                asked = true;
                return Task.FromResult(true);
            }));

            Assert.IsFalse(asked);
            Assert.AreEqual(before, Held);
        }
    }
}
