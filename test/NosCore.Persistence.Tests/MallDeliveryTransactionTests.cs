//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MallService;
using NosCore.Tests.Shared;
using SpecLight;
using Entities = NosCore.Database.Entities;

namespace NosCore.Persistence.Tests
{
    [TestClass]
    public class MallDeliveryTransactionTests
    {
        private const short Potion = 1012;

        private PostgresDatabase _database;
        private TestWorld World;
        private ClientSession Player;
        private bool _markFails;

        [TestInitialize]
        public async Task SetupAsync()
        {
            _database = await PostgresDatabase.CreateAsync();
            World = await TestWorld.CreateAsync(_database);
            World.Inject<IItemCatalog>(new ItemCatalog(World.ItemList));
            World.Freeze<Mock<IMailHub>>().Setup(m => m.ShowStoredMailAsync(It.IsAny<long>())).ThrowsAsync(new TimeoutException());
            Player = await World.CreateSessionAsync();
            var deliveries = DaoMock.Create<MallDeliveryDto, Guid>();
            deliveries.Setup(d => d.Where(It.IsAny<Expression<Func<MallDeliveryDto, bool>>>()))
                .Returns((Expression<Func<MallDeliveryDto, bool>> p) => World.MallDeliveryDao.Where(p));
            deliveries.Setup(d => d.TryInsertOrUpdateAsync(It.IsAny<MallDeliveryDto>()))
                .Returns((MallDeliveryDto d) => _markFails ? Task.FromResult<MallDeliveryDto?>(null) : World.MallDeliveryDao.TryInsertOrUpdateAsync(d));
            World.Inject(deliveries.Object);
        }

        [TestCleanup]
        public async Task CleanupAsync()
        {
            if (_database is { } database)
            {
                await database.DisposeAsync();
            }
        }

        [TestMethod]
        public async Task APurchaseIsStoredWhileTheMasterIsDown()
        {
            await new Spec("A purchase is stored as a parcel and marked delivered while the master server is down")
                .GivenAsync(PotionsWereBought)
                .WhenAsync(TheMallIsSynced)
                .ThenAsync(_ParcelsAnd_DeliveredPurchasesAreStored, 1, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AParcelIsNotKeptWhenItsPurchaseCannotBeMarked()
        {
            await new Spec("A parcel is not kept when its purchase cannot be marked delivered, so the next sync sends only one")
                .GivenAsync(PotionsWereBought)
                .And(MarkingFails_, true)
                .WhenAsync(TheMallIsSynced)
                .ThenAsync(_ParcelsAnd_DeliveredPurchasesAreStored, 0, 0)
                .And(MarkingFails_, false)
                .AndAsync(TheMallIsSynced)
                .AndAsync(_ParcelsAnd_DeliveredPurchasesAreStored, 1, 1)
                .ExecuteAsync();
        }

        private async Task PotionsWereBought() =>
            Assert.IsNotNull(await World.MallDeliveryDao.TryInsertOrUpdateAsync(new MallDeliveryDto
            {
                Id = Guid.NewGuid(),
                CharacterId = Player.Character.CharacterId,
                VNum = Potion,
                Amount = 3,
                CreatedAt = World.Clock.GetCurrentInstant()
            }));

        private void MarkingFails_(bool fails) => _markFails = fails;

        private Task TheMallIsSynced() => World.Create<MallDeliveryService>().DeliverPendingAsync(Player.Character);

        private async Task _ParcelsAnd_DeliveredPurchasesAreStored(int parcels, int delivered)
        {
            await using var context = _database.CreateContext();
            Assert.AreEqual(parcels, await context.Set<Entities.Mail>().CountAsync(m => m.ItemInstance.Amount == 3));
            Assert.AreEqual(parcels, await context.Set<Entities.ItemInstance>().CountAsync(i => i.ItemVNum == Potion));
            Assert.AreEqual(delivered, await context.Set<Entities.MallDelivery>().CountAsync(d => d.DeliveredAt != null));
        }
    }
}
