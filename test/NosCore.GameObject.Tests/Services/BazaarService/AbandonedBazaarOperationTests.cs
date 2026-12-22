//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//


using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Dao;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Bazaar;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.BazaarService
{
    [TestClass]
    public class AbandonedBazaarOperationTests
    {
        private const long Seller = 1;
        private const long Buyer = 2;

        private TestWorld World;
        private BazaarTestMaster Master;
        private long ListingId;
        private Guid OperationId;
        private readonly HashSet<long> Online = [];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Master = World.Create<BazaarTestMaster>();
            ListingId = await Master.ListAsync(Seller, "seller", 1012, 10, 50);
        }

        [TestMethod]
        public async Task ABuyTheStoppedChannelHadSavedIsSettled()
        {
            await new Spec("A buy the stopped channel had saved is settled")
                .GivenAsync(TheBuyerBuys_, (short)3)
                .AndAsync(TheBuyerWasSavedWithTheBuy)
                .And(TheChannelStoppedLongAgo)
                .WhenAsync(TheMasterResolvesAbandonedOperations)
                .ThenAsync(TheBuyShouldBe_, BazaarOperationState.Settled)
                .And(TheListingShouldHold_, (short)7)
                .AndAsync(TheSavedBuyShouldBeForgotten)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABuyTheStoppedChannelNeverSavedIsCompensated()
        {
            await new Spec("A buy the stopped channel never saved is compensated")
                .GivenAsync(TheBuyerBuys_, (short)3)
                .And(TheChannelStoppedLongAgo)
                .WhenAsync(TheMasterResolvesAbandonedOperations)
                .ThenAsync(TheBuyShouldBe_, BazaarOperationState.Compensated)
                .And(TheListingShouldHold_, (short)10)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARecentBuyIsLeftToItsChannel()
        {
            await new Spec("A recent buy is left to its channel")
                .GivenAsync(TheBuyerBuys_, (short)3)
                .WhenAsync(TheMasterResolvesAbandonedOperations)
                .ThenAsync(TheBuyShouldBe_, BazaarOperationState.Pending)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABuyOfACharacterStillOnlineIsLeftToItsChannel()
        {
            await new Spec("A buy of a character still online is left to its channel")
                .GivenAsync(TheBuyerBuys_, (short)3)
                .And(TheChannelStoppedLongAgo)
                .And(TheBuyerIsOnline)
                .WhenAsync(TheMasterResolvesAbandonedOperations)
                .ThenAsync(TheBuyShouldBe_, BazaarOperationState.Pending)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACompensationForgetsASaveThatWasUndone()
        {
            await new Spec("A compensation forgets a save that was undone")
                .GivenAsync(TheBuyerBuys_, (short)3)
                .AndAsync(TheBuyerWasSavedWithTheBuy)
                .WhenAsync(TheChannelCompensatesTheBuy)
                .ThenAsync(TheSavedBuyShouldBeForgotten)
                .ExecuteAsync();
        }

        private async Task TheBuyerBuys_(short amount)
        {
            OperationId = Guid.NewGuid();
            Assert.IsTrue(await Master.Hub.BuyBazaarAsync(OperationId, ListingId, amount, 50, Buyer));
        }

        private Task TheBuyerWasSavedWithTheBuy() =>
            Master.AppliedOperationDao.TryInsertOrUpdateAsync(new AppliedBazaarOperationDto
            {
                BazaarOperationId = OperationId,
                CharacterId = Buyer
            }).OrThrowAsync();

        private void TheChannelStoppedLongAgo() =>
            World.Clock.Advance(GameObject.Services.BazaarService.BazaarSettlementService.AbandonedAfter + NodaTime.Duration.FromMinutes(1));

        private void TheBuyerIsOnline() => Online.Add(Buyer);

        private Task TheMasterResolvesAbandonedOperations() => Master.Settlement.ResolveAbandonedAsync(Online);

        private Task TheChannelCompensatesTheBuy() => Master.Hub.CompensateBazaarAsync(OperationId);

        private async Task TheBuyShouldBe_(BazaarOperationState state) =>
            Assert.AreEqual(state, (await Master.OperationDao.FirstOrDefaultAsync(s => s.BazaarOperationId == OperationId))
                .NotNull().State);

        private void TheListingShouldHold_(short amount) =>
            Assert.AreEqual(amount, Master.Registry.GetById(ListingId).NotNull().ItemInstance.NotNull().Amount);

        private async Task TheSavedBuyShouldBeForgotten() =>
            Assert.IsNull(await Master.AppliedOperationDao.FirstOrDefaultAsync(s => s.BazaarOperationId == OperationId));
    }
}
