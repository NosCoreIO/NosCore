//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BazaarService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.ShopService;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD.Steps;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ItemGeneration
{
    [TestClass]
    public class PartnerGearFromUntradableGearTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IBazaarListingService> Bazaar;

        private bool IsHeld => Session.Character.Inventory.LoadBySlotAndType(0, NoscorePocketType.Equipment) != null;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Session.Character.Gold = 1000;
            Bazaar = World.Freeze<Mock<IBazaarListingService>>();
            Bazaar.Setup(s => s.AddAsync(It.IsAny<BazaarItemDto>(), It.IsAny<IItemInstance>(), It.IsAny<Guid>())).ReturnsAsync(true);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task ItSellsToAShopOnlyIfTheOriginalDid(bool changesHands)
        {
            HoldAPartnersPieceMadeFrom(Gear(2, changesHands));
            Session.WithNpcAt(100, Session.Character.PositionX, Session.Character.PositionY);
            Session.WithWindowOpenedAt(100, NpcDialogWindow.Shop);

            await World.Create<NpcSellService>().SellAsync(Session, NoscorePocketType.Equipment, 0, 1);

            Assert.AreEqual(!changesHands, IsHeld);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task ItIsDroppedOnlyIfTheOriginalCouldBe(bool changesHands)
        {
            HoldAPartnersPieceMadeFrom(Gear(2, changesHands));

            await World.Create<ItemDropService>().PutAsync(Session, PocketType.Equipment, 0, 1);

            Assert.AreEqual(!changesHands, IsHeld);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task ItIsListedOnTheBazaarOnlyIfTheOriginalCouldBe(bool changesHands)
        {
            HoldAPartnersPieceMadeFrom(Gear(2, changesHands));

            await World.Create<BazaarDesk>().ListAsync(Session, new CRegPacket
            {
                Inventory = (byte)PocketType.Equipment, Slot = 0, Amount = 1, Price = 1, Durability = BazaarListingDuration.OneDay
            });

            Assert.AreEqual(!changesHands, IsHeld);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task ItIsOfferedInAPrivateShopOnlyIfTheOriginalCouldBe(bool changesHands)
        {
            HoldAPartnersPieceMadeFrom(Gear(2, changesHands));
            Session.Character.MapInstance = World.GetBaseMap(1);

            await World.Create<PersonalShopService>().OpenAsync(Session, "shop",
                [new MShopItemSubPacket { Type = PocketType.Equipment, Slot = 0, Amount = 1, Price = 1 }]);

            Assert.AreEqual(changesHands, Session.Character.Shop != null);
        }

        private void HoldAPartnersPieceMadeFrom(Item original)
        {
            var piece = (WearableInstance)World.CreateItemGenerator([Gear(1, true)]).Create(1, 1);
            piece.MadeFrom = original;
            Session.Character.Hold(piece, NoscorePocketType.Equipment, 0);
        }

        // Tradable either way, so what refuses the piece is the rule about selling or dropping.
        private static Item Gear(short vnum, bool changesHands) => new()
        {
            VNum = vnum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon, EquipmentSlot = EquipmentType.MainWeapon,
            Price = 2000, IsTradable = true, IsSoldable = changesHands, IsDroppable = changesHands,
        };
    }
}
