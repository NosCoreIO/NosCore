//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.SaveService;
using NosCore.Tests.Shared;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.SaveService
{
    [TestClass]
    public class PayThenTests
    {
        private readonly Mock<ISaveService> _saves = new();
        private ClientSession _session;
        private long? _stored;

        [TestInitialize]
        public async Task SetupAsync()
        {
            _session = await (await TestWorld.CreateAsync()).CreateSessionAsync();
            _session.Character.Gold = 1000;
            _saves.Setup(s => s.SaveAsync(_session)).ReturnsAsync(() =>
            {
                _stored = _session.Character.Gold;
                return true;
            });
        }

        [TestMethod]
        public async Task TheGoldIsStoredAsSpentBeforeThePurchaseIsMade()
        {
            long? storedWhenBuying = null;

            Assert.IsTrue(await _saves.Object.PayThenAsync(_session, 400, () =>
            {
                storedWhenBuying = _stored;
                return Task.FromResult(true);
            }));

            Assert.AreEqual(600, storedWhenBuying);
            Assert.AreEqual(600, _session.Character.Gold);
        }

        [TestMethod]
        public async Task ARefusedPurchaseGivesTheGoldBack()
        {
            Assert.IsFalse(await _saves.Object.PayThenAsync(_session, 400, () => Task.FromResult(false)));

            Assert.AreEqual(1000, _session.Character.Gold);
        }

        [TestMethod]
        public async Task APurchaseThatFailsGivesTheGoldBack()
        {
            await Assert.ThrowsExactlyAsync<TimeoutException>(() =>
                _saves.Object.PayThenAsync(_session, 400, () => throw new TimeoutException()));

            Assert.AreEqual(1000, _session.Character.Gold);
        }

        [TestMethod]
        public async Task NothingIsBoughtWhenThePaymentCannotBeStored()
        {
            var asked = false;
            _saves.Setup(s => s.SaveAsync(_session)).ReturnsAsync(false);

            Assert.IsFalse(await _saves.Object.PayThenAsync(_session, 400, () =>
            {
                asked = true;
                return Task.FromResult(true);
            }));

            Assert.IsFalse(asked);
            Assert.AreEqual(1000, _session.Character.Gold);
        }
    }
}
