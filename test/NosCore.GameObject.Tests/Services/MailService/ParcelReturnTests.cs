//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MailService;
using NosCore.GameObject.Services.SaveService;
using NosCore.Tests.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.MailService
{
    // An item given back to a full bag goes through the real parcel box and is taken out again.
    [TestClass]
    public class ParcelReturnTests
    {
        private const short WeaponVNum = 9901;
        private const short BeadVNum = 9902;
        private const short SeedVNum = 1012;
        private const short OtherMainVNum = 1013;
        private TestWorld World;
        private ClientSession _session;
        private ParcelRegistry _parcels;
        private ItemDeliveryService _delivery;
        private Mock<ISaveService> _saves;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.UseReal<IParcelClaimService, ParcelClaimService>();
            World.ItemList.Add(new Item { VNum = WeaponVNum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon });
            World.ItemList.Add(new Item { VNum = BeadVNum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Box });
            World.Inject<IItemCatalog>(new ItemCatalog(World.ItemList));
            _session = await World.CreateSessionAsync();
            World.ChannelHub.Setup(c => c.GetCommunicationChannels()).ReturnsAsync(new List<ChannelInfo>());
            World.Freeze<Mock<IPubSubHub>>().Setup(p => p.GetSubscribersAsync()).ReturnsAsync(new List<Subscriber>());
            _parcels = World.Create<ParcelRegistry>();
            await _parcels.LoadAsync();
            World.Inject<IParcelRegistry>(_parcels);
            World.Inject<IMailHub>(new MailHub(World.Create<NosCore.GameObject.Services.MailService.MailService>()));
            _saves = World.Freeze<Mock<ISaveService>>();
            _saves.Setup(s => s.SaveAsync(It.IsAny<ClientSession>(), It.IsAny<Func<Task<bool>>>()))
                .Returns((ClientSession _, Func<Task<bool>> alongside) => alongside());
            World.Inject<IParcelPostService>(World.Create<ParcelPostService>());
            _delivery = World.Create<ItemDeliveryService>();
            World.Inject<IItemDeliveryService>(_delivery);
        }

        [TestMethod]
        public async Task AnItemSentToTheParcelBoxSavesTheCharacterAtOnce()
        {
            await AWeaponWaitingInTheParcelBoxAsync();

            _saves.Verify(s => s.SaveAsync(_session, It.IsAny<Func<Task<bool>>>()), Times.Once);
        }

        [TestMethod]
        public async Task AClaimedParcelSavesTheCharacterAtOnce()
        {
            var mail = await AWeaponWaitingInTheParcelBoxAsync();
            _saves.Invocations.Clear();

            await ClaimAsync(mail);

            Assert.AreEqual(1, WeaponsInTheBag());
            Assert.IsFalse(IsInTheParcelBox(mail));
            _saves.Verify(s => s.SaveAsync(_session, It.IsAny<Func<Task<bool>>>()), Times.Once);
        }

        [TestMethod]
        public async Task AnItemThatFitsInTheBagSavesNothing()
        {
            await _delivery.DeliverAsync(_session.Character, World.GenerateItemProvider().Create(SeedVNum, 1));

            _saves.Verify(s => s.SaveAsync(It.IsAny<ClientSession>(), It.IsAny<Func<Task<bool>>>()), Times.Never);
        }

        [TestMethod]
        public async Task AWeaponReturnedToAFullBagComesBackWithItsOptions()
        {
            var weapon = Holds(WeaponVNum);
            Assert.IsNotNull(await World.ItemInstanceDao.TryInsertOrUpdateAsync(weapon.ItemInstance));
            Assert.IsNotNull(await World.EquipmentOptionDao.TryInsertOrUpdateAsync(new EquipmentOptionDto
            {
                Id = Guid.NewGuid(), WearableInstanceId = weapon.ItemInstanceId, Type = 3, Level = 2, Value = 40
            }));

            var back = await ReturnedToAFullBagAndTakenOutAsync(weapon);

            var options = await World.EquipmentOptionDao.Where(o => o.WearableInstanceId == back.ItemInstanceId).ToListAsync();
            Assert.AreEqual((short)WeaponVNum, back.ItemInstance.ItemVNum);
            Assert.AreEqual((3, 2, 40), options.Select(o => ((int)o.Type, (int)o.Level, o.Value)).Single());
        }

        [TestMethod]
        public async Task ABeadReturnedToAFullBagKeepsWhatItHolds()
        {
            var bead = Holds(BeadVNum);
            var holder = (BoxInstance)bead.ItemInstance;
            holder.HoldingVNum = 333;
            holder.SpLevel = 7;

            var back = await ReturnedToAFullBagAndTakenOutAsync(bead);

            var held = back.ItemInstance as BoxInstance;
            Assert.AreEqual((short?)333, held?.HoldingVNum);
            Assert.AreEqual((byte?)7, held?.SpLevel);
        }

        private async Task<MailData> AWeaponWaitingInTheParcelBoxAsync()
        {
            var inventory = _session.Character.Inventory;
            var weapon = Holds(WeaponVNum);
            Assert.IsTrue(inventory.TryConsume(weapon, 1));
            while (inventory.CountItemInAnPocket(NoscorePocketType.Equipment) < World.InventoryService.GetMaxSlots(_session.Character, NoscorePocketType.Equipment))
            {
                Holds(BeadVNum);
            }

            await _delivery.ReturnConsumedAsync(_session.Character, weapon, 1);
            World.InventoryService.DeleteFromTypeAndSlot(_session.Character, NoscorePocketType.Equipment, 0);
            return _parcels.GetMails(_session.Character.CharacterId, false).Values.Single();
        }

        private Task<ParcelClaim> ClaimAsync(MailData mail) =>
            World.Create<ParcelClaimService>().ClaimAsync(_session, mail.MailId);

        private int WeaponsInTheBag() =>
            _session.Character.Inventory.Values.Count(i => i.ItemInstance.ItemVNum == WeaponVNum);

        private bool IsInTheParcelBox(MailData mail) =>
            _parcels.GetMails(_session.Character.CharacterId, false).ContainsKey(mail.MailId);

        private async Task<InventoryItemInstance> ReturnedToAFullBagAndTakenOutAsync(InventoryItemInstance source)
        {
            var inventory = _session.Character.Inventory;
            Assert.IsTrue(inventory.TryConsume(source, 1));
            while (inventory.CountItemInAnPocket(NoscorePocketType.Equipment) < World.InventoryService.GetMaxSlots(_session.Character, NoscorePocketType.Equipment))
            {
                Holds(WeaponVNum);
            }

            await _delivery.ReturnConsumedAsync(_session.Character, source, 1);
            World.InventoryService.DeleteFromTypeAndSlot(_session.Character, NoscorePocketType.Equipment, 0);
            var mail = _parcels.GetMails(_session.Character.CharacterId, false).Values.Single();
            await World.Create<ParcelClaimService>().ClaimAsync(_session, mail.MailId);
            return inventory.LoadBySlotAndType(0, NoscorePocketType.Equipment).NotNull();
        }

        private InventoryItemInstance Holds(short vnum, short amount = 1)
        {
            var entry = InventoryItemInstance.Create(World.GenerateItemProvider().Create(vnum, amount), _session.Character.CharacterId);
            World.InventoryService.AddItemToPocket(_session.Character, entry);
            return entry;
        }
    }
}
