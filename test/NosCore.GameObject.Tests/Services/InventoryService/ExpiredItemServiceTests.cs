//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Miniland;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.InventoryService
{
    [TestClass]
    public class ExpiredItemServiceTests
    {
        private const short CostumeVNum = 4000;
        private const short MiniPetVNum = 8585;

        private TestWorld World;
        private ClientSession Session;
        private InventoryItemInstance Item;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        [TestMethod]
        public async Task AWornItemPastItsTimeIsTakenOffAndDeleted()
        {
            await new Spec("A worn item past its usage time is taken off and deleted")
                .Given(AWorn_ExpiringIn_Minutes, EquipmentType.CostumeSuit, 0)
                .WhenAsync(ExpiredItemsAreRemoved)
                .Then(TheItemShouldBeGone)
                .And(TheEquipmentShouldBeResent)
                .And(ThePlayerShouldBeToldTheItemDisappeared)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemInTheBagPastItsTimeIsDeleted()
        {
            await new Spec("An item in the bag past its usage time is deleted and its slot emptied")
                .Given(ABagItemExpiringIn_Minutes, -1)
                .WhenAsync(ExpiredItemsAreRemoved)
                .Then(TheItemShouldBeGone)
                .And(TheBagSlotShouldBeEmptied)
                .And(ThePlayerShouldBeToldTheItemDisappeared)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemWithTimeLeftIsKept()
        {
            await new Spec("An item with usage time left is kept")
                .Given(AWorn_ExpiringIn_Minutes, EquipmentType.CostumeSuit, 1)
                .WhenAsync(ExpiredItemsAreRemoved)
                .Then(TheItemShouldStillBeThere)
                .And(NothingShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemIsRemovedOnceItsTimeRunsOut()
        {
            await new Spec("An item is removed once the clock passes its delete time")
                .Given(AWorn_ExpiringIn_Minutes, EquipmentType.CostumeSuit, 1)
                .And(TheClockMoves_Minutes, 2)
                .WhenAsync(ExpiredItemsAreRemoved)
                .Then(TheItemShouldBeGone)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnExpiredMiniPetLeavesTheMap()
        {
            await new Spec("An expired mini pet is removed from the map")
                .Given(AWorn_ExpiringIn_Minutes, EquipmentType.MiniPet, 0)
                .WhenAsync(ExpiredItemsAreRemoved)
                .Then(TheItemShouldBeGone)
                .And(TheMapShouldBeToldTheMiniPetLeft)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnExpiredWarehouseIsTakenOffTheMiniland()
        {
            var service = await World.OpenMinilandAsync(Session);
            ABagItemExpiringIn_Minutes(0);
            Item.Type = NoscorePocketType.Miniland;
            service.AddMinilandObject(new MapDesignObject { MapX = 5, MapY = 5 }, Session.Character.CharacterId, Item);
            var miniland = World.MapInstanceAccessorService
                .GetMapInstance(service.GetMiniland(Session.Character.CharacterId).MapInstanceId).NotNull();

            await ExpiredItemsAreRemoved();

            TheItemShouldBeGone();
            Assert.AreEqual(0, miniland.MapDesignObjects.Count);
            Assert.IsFalse(miniland.LastPackets.OfType<MlobjPacket>().Single().InUse);
        }

        private void AWorn_ExpiringIn_Minutes(EquipmentType slot, int minutes)
        {
            Item = Holds(slot, minutes);
            Item.Type = NoscorePocketType.Wear;
            Item.Slot = (short)slot;
        }

        private void ABagItemExpiringIn_Minutes(int minutes)
        {
            Item = Holds(EquipmentType.CostumeSuit, minutes);
            Item.Type = NoscorePocketType.Equipment;
            Item.Slot = 3;
        }

        private InventoryItemInstance Holds(EquipmentType slot, int minutes)
        {
            var vnum = slot == EquipmentType.MiniPet ? MiniPetVNum : CostumeVNum;
            var instance = new WearableInstance(new Item
            {
                VNum = vnum,
                Type = NoscorePocketType.Equipment,
                ItemType = ItemType.Fashion,
                EquipmentSlot = slot,
                ItemValidTime = 3600,
            }, new Mock<ILogger<WearableInstance>>().Object, World.LogLanguageLocalizer)
            {
                ItemVNum = vnum,
                BoundCharacterId = Session.Character.CharacterId,
                ItemDeleteTime = World.Clock.GetCurrentInstant().Plus(Duration.FromMinutes(minutes)),
            };
            var item = InventoryItemInstance.Create(instance, Session.Character.CharacterId);
            Session.Character.Inventory[item.ItemInstanceId] = item;
            return item;
        }

        private void TheClockMoves_Minutes(int minutes) => World.Clock.AdvanceMinutes(minutes);

        private async Task ExpiredItemsAreRemoved()
        {
            Session.LastPackets.Clear();
            Session.Character.MapInstance.LastPackets.Clear();
            await World.Create<ExpiredItemService>().RemoveExpiredAsync(Session.Character);
        }

        private void TheItemShouldBeGone() =>
            Assert.IsFalse(Session.Character.Inventory.ContainsKey(Item.ItemInstanceId));

        private void TheItemShouldStillBeThere() =>
            Assert.IsTrue(Session.Character.Inventory.ContainsKey(Item.ItemInstanceId));

        private void NothingShouldBeSent() => Assert.AreEqual(0, Session.LastPackets.Count);

        private void TheEquipmentShouldBeResent()
        {
            Assert.AreEqual(1, Session.LastPackets.OfType<EquipPacket>().Count());
            Assert.AreEqual(1, Session.Character.MapInstance.LastPackets.OfType<EqPacket>().Count());
        }

        private void TheBagSlotShouldBeEmptied()
        {
            PacketAssert.AreEqual(((InventoryItemInstance?)null).GeneratePocketChange(PocketType.Equipment, Item.Slot),
                Session.LastPackets.OfType<IvnPacket>().Single());
        }

        private void ThePlayerShouldBeToldTheItemDisappeared()
        {
            var sayi = Session.LastPackets.OfType<SayiPacket>().Single();
            Assert.AreEqual(Game18NConstString.ItemDisappeared, sayi.Message);
            Assert.AreEqual(SayColorType.Yellow, sayi.Type);
            Assert.AreEqual(Item.ItemInstance.ItemVNum.ToString(), sayi.Game18NArguments.First());
        }

        private void TheMapShouldBeToldTheMiniPetLeft() =>
            Assert.AreEqual(1, Session.Character.MapInstance.LastPackets.OfType<MinipetPacket>().Count());
    }
}
