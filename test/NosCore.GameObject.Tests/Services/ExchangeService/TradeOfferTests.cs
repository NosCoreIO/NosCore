//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Ecs;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ExchangeService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ClientPackets.Exchanges;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Exchanges;
using NosCore.Packets.ServerPackets.UI;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ExchangeService
{
    [TestClass]
    public class TradeOfferTests
    {
        private TestWorld World;
        private TradeService Trade;
        private ClientSession Session;
        private ClientSession TargetSession;
        private Mock<IExchangeService> ExchangeService;
        private ItemGenerationService ItemProvider;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            TargetSession = await World.CreateSessionAsync();
            ExchangeService = World.Freeze<Mock<IExchangeService>>();

            var items = new List<ItemDto>
            {
                new Item { Type = NoscorePocketType.Main, VNum = 1012, IsTradable = true },
                new Item { Type = NoscorePocketType.Main, VNum = 1013, IsTradable = false },
                new Item { Type = NoscorePocketType.Equipment, VNum = 1014, IsTradable = true, ItemType = ItemType.Fashion },
                new Item { Type = NoscorePocketType.Equipment, VNum = 1015, IsTradable = true, ItemType = ItemType.Weapon }
            };
            ItemProvider = World.CreateItemGenerator(items);

            Trade = World.Create<TradeService>();
        }

        [TestMethod]
        public async Task SettingGoldMoreThanAvailableShouldBeIgnored()
        {
            await new Spec("Setting gold more than available should be ignored")
                .Given(CharacterHasNoGold)
                .WhenAsync(SettingGoldInExchange)
                .Then(ExchangeGoldShouldNotBeSet)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AddingNonTradableItemShouldCloseExchange()
        {
            await new Spec("Adding non tradable item should close exchange")
                .Given(CharacterHasNonTradableItem)
                .And(ExchangeIsOpenWithTarget)
                .WhenAsync(AddingNonTradableItemToExchange)
                .Then(ExchangeShouldBeClosed)
                .And(ThePlayerShouldBeToldTheItemCannotBeTraded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AddingABoundItemShouldCloseExchange()
        {
            await new Spec("A costume bound to its wearer cannot be offered in a trade")
                .Given(CharacterHasEquipment_Of_, (short)1014, 99L)
                .And(ExchangeIsOpenWithTarget)
                .WhenAsync(AddingTheEquipmentToExchange)
                .Then(ExchangeShouldBeClosed)
                .And(ThePlayerShouldBeToldTheItemCannotBeTraded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AddingATimedItemWhoseTimeHasStartedShouldCloseExchange()
        {
            await new Spec("A timed costume whose usage time has started cannot be offered in a trade")
                .Given(CharacterHasAnActivatedEquipment_, (short)1014)
                .And(ExchangeIsOpenWithTarget)
                .WhenAsync(AddingTheEquipmentToExchange)
                .Then(ExchangeShouldBeClosed)
                .And(ThePlayerShouldBeToldTheItemCannotBeTraded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AddingAWeaponWithAnOwnerShouldSucceed()
        {
            await new Spec("A weapon's owner only gates its shell options, so it can still be offered")
                .Given(CharacterHasEquipment_Of_, (short)1015, 99L)
                .And(ExchangeIsOpenWithTarget)
                .WhenAsync(AddingTheEquipmentToExchange)
                .Then(ExchangeShouldNotBeClosed)
                .And(OneItemShouldBeOffered)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AddingTradableItemShouldSucceed()
        {
            await new Spec("Adding tradable item should succeed")
                .Given(CharacterHasTradableItem)
                .And(ExchangeIsOpenWithTarget)
                .WhenAsync(AddingTradableItemToExchange)
                .Then(ItemShouldBeAddedToExchange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SettingValidGoldShouldUpdateExchange()
        {
            await new Spec("Setting valid gold should update exchange")
                .Given(CharacterHasGold)
                .And(ExchangeIsOpenWithTarget)
                .WhenAsync(SettingGoldInExchange)
                .Then(ExchangeGoldShouldBeSet)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GoldOnlyOfferShouldNotCloseExchange()
        {
            await new Spec("Gold only offer should not close exchange")
                .Given(CharacterHasGold)
                .And(ExchangeIsOpenWithTarget)
                .WhenAsync(OfferingOnlyGold)
                .Then(ExchangeShouldNotBeClosed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GoldOnlyOfferShouldSetGold()
        {
            await new Spec("Gold only offer should set gold")
                .Given(CharacterHasGold)
                .And(ExchangeIsOpenWithTarget)
                .WhenAsync(OfferingOnlyGold)
                .Then(ExchangeGoldShouldBeSet)
                .ExecuteAsync();
        }

        private void CharacterHasNoGold()
        {
            Session.Character.Gold = 0;
            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        private void CharacterHasGold()
        {
            Session.Character.Gold = 10000;
            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        private void CharacterHasNonTradableItem()
        {
            World.InventoryService.AddItemToPocket(Session.Character,
                InventoryItemInstance.Create(ItemProvider.Create(1013, 1), 0),
                NoscorePocketType.Main, 0);
            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        private void CharacterHasTradableItem()
        {
            World.InventoryService.AddItemToPocket(Session.Character,
                InventoryItemInstance.Create(ItemProvider.Create(1012, 10), 0),
                NoscorePocketType.Main, 0);
            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        private void CharacterHasEquipment_Of_(short vnum, long ownerId)
        {
            var item = ItemProvider.Create(vnum, 1);
            item.BoundCharacterId = ownerId;
            World.InventoryService.AddItemToPocket(Session.Character, InventoryItemInstance.Create(item, 0),
                NoscorePocketType.Equipment, 0);
            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        private void CharacterHasAnActivatedEquipment_(short vnum)
        {
            var item = ItemProvider.Create(vnum, 1);
            item.ItemDeleteTime = Instant.FromUtc(2030, 1, 1, 0, 0);
            World.InventoryService.AddItemToPocket(Session.Character, InventoryItemInstance.Create(item, 0),
                NoscorePocketType.Equipment, 0);
            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        private async Task AddingTheEquipmentToExchange()
        {
            await Trade.OfferAsync(Session, 0, 0, new List<ExcListSubPacket?>
                {
                    new() { Slot = 0, PocketType = PocketType.Equipment, Amount = 1 }
                });
        }

        private void OneItemShouldBeOffered()
        {
            var characterId = Session.Character.CharacterId;
            ExchangeService.Verify(x => x.SetOffer(It.Is<PlayerComponentBundle>(p => p.CharacterId == characterId), 0, 0,
                It.Is<IReadOnlyDictionary<InventoryItemInstance, short>>(d => d.Count == 1)), Times.Once);
        }

        private void ExchangeIsOpenWithTarget()
        {
            TargetSession.Character.MapInstance = Session.Character.MapInstance;
            Assert.IsTrue(PlayerOccupation.TryStartTrade(Session.Character, TargetSession.Character));
            ExchangeService.Setup(x => x.CancelExchangeAsync(It.IsAny<ClientSession>())).ReturnsAsync(true);
        }

        private async Task SettingGoldInExchange()
        {
            await Trade.OfferAsync(Session, 5000, 0, new List<ExcListSubPacket?>());
        }

        private async Task AddingNonTradableItemToExchange()
        {
            await Trade.OfferAsync(Session, 0, 0, new List<ExcListSubPacket?>
                {
                    new() { Slot = 0, PocketType = PocketType.Main, Amount = 1 }
                });
        }

        private async Task AddingTradableItemToExchange()
        {
            await Trade.OfferAsync(Session, 0, 0, new List<ExcListSubPacket?>
                {
                    new() { Slot = 0, PocketType = PocketType.Main, Amount = 5 }
                });
        }

        private async Task OfferingOnlyGold()
        {
            await Trade.OfferAsync(Session, 5000, 0, null);
        }

        private void ExchangeGoldShouldNotBeSet()
        {
            ExchangeService.Verify(x => x.SetOffer(It.IsAny<PlayerComponentBundle>(), It.IsAny<long>(), It.IsAny<long>(),
                It.IsAny<IReadOnlyDictionary<InventoryItemInstance, short>>()), Times.Never);
        }

        private void ExchangeShouldNotBeClosed()
        {
            ExchangeService.Verify(x => x.CancelExchangeAsync(It.IsAny<ClientSession>()), Times.Never);
        }

        private void ExchangeGoldShouldBeSet()
        {
            var characterId = Session.Character.CharacterId;
            ExchangeService.Verify(x => x.SetOffer(It.Is<PlayerComponentBundle>(p => p.CharacterId == characterId), 5000, 0,
                It.IsAny<IReadOnlyDictionary<InventoryItemInstance, short>>()), Times.Once);
        }

        private void ExchangeShouldBeClosed()
        {
            ExchangeService.Verify(x => x.CancelExchangeAsync(Session), Times.Once);
        }

        private void ThePlayerShouldBeToldTheItemCannotBeTraded()
        {
            PacketAssert.AreEqual(Session.Character.GenerateSayi(SayColorType.Red, Game18NConstString.SomeItemsCannotBeTraded),
                Session.LastPackets.OfType<SayiPacket>().Single());
        }

        private void ItemShouldBeAddedToExchange()
        {
            var characterId = Session.Character.CharacterId;
            ExchangeService.Verify(x => x.SetOffer(It.Is<PlayerComponentBundle>(p => p.CharacterId == characterId), 0, 0,
                It.Is<IReadOnlyDictionary<InventoryItemInstance, short>>(d => d.Count == 1 && d.Values.Single() == 5)), Times.Once);
        }
    }
}
