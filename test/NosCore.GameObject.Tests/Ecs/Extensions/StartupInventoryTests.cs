//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Ecs.Extensions
{
    [TestClass]
    public class StartupInventoryTests
    {
        private const long OwnerId = 1;

        private TestWorld World;
        private ClientSession _session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
        }

#pragma warning disable CS0618
        private static IvnSubPacket PocketChange(PocketType type, IvnSubPacket item) =>
            new IvnPacket { Type = type, IvnSubPackets = [item] }.WireSubPackets.NotNull().Single();

        private InvPacket Pocket(PocketType type) =>
            _session.Character.GenerateInv(NullLogger.Instance, World.LogLanguageLocalizer)
                .OfType<InvPacket>().Single(p => p.Type == type);
#pragma warning restore CS0618

        [TestMethod]
        public void ASpecialistCardInTheBagIsListedInTheEquipmentPocket()
        {
            var card = new SpecialistInstance(new Item
            {
                VNum = 901, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist, EquipmentSlot = EquipmentType.Sp
            })
            {
                Amount = 1,
                Upgrade = 7,
                SpStoneUpgrade = 3,
            };
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(card, _session.Character.CharacterId), NoscorePocketType.Equipment, 1);

            var listed = Pocket(PocketType.Equipment).IvnSubPackets.NotNull().Single();

            Assert.AreEqual((short)901, listed.VNum);
            Assert.AreEqual((short)1, listed.Slot);
            Assert.AreEqual((short)7, listed.UpgradeDesign);
            Assert.AreEqual((byte)3, listed.SecondUpgrade);
            Assert.IsFalse(Pocket(PocketType.Costume).IvnSubPackets.NotNull().Any());
        }

        [TestMethod]
        public void ACardHolderInTheBagIsListedInTheEquipmentPocket()
        {
            var holder = new BoxInstance(new Item
            {
                VNum = 287, Type = NoscorePocketType.Equipment, ItemType = ItemType.Box, ItemSubType = 2
            })
            {
                Amount = 1,
                HoldingVNum = 901,
                Upgrade = 5,
            };
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(holder, _session.Character.CharacterId), NoscorePocketType.Equipment, 0);

            var listed = Pocket(PocketType.Equipment).IvnSubPackets.NotNull().Single();

            Assert.AreEqual((short)287, listed.VNum);
            Assert.AreEqual((short)0, listed.Slot);
            Assert.AreEqual((short)5, listed.UpgradeDesign);
        }

        [TestMethod]
        public void ARaidBoxWhoseSlotColumnReadsAsSpIsStillListed()
        {
            var box = new BoxInstance(new Item
            {
                VNum = 4684, Type = NoscorePocketType.Equipment, ItemType = ItemType.Box, ItemSubType = 3, EquipmentSlot = EquipmentType.Sp
            })
            {
                Amount = 1,
                Rare = 7,
            };
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(box, _session.Character.CharacterId), NoscorePocketType.Equipment, 0);

            var listed = Pocket(PocketType.Equipment).IvnSubPackets.NotNull().Single();

            Assert.AreEqual((short)4684, listed.VNum);
            Assert.AreEqual((short)7, listed.RareAmount);
        }

        [TestMethod]
        public void ASpecialistCardMovedIntoTheBagKeepsItsPerfection()
        {
            var card = new SpecialistInstance(new Item { VNum = 901, ItemType = ItemType.Specialist, EquipmentSlot = EquipmentType.Sp })
            {
                SpStoneUpgrade = 3,
            };

            Assert.AreEqual((byte)3, card.GenerateIvnSubPacket(PocketType.Equipment, 4, OwnerId).SecondUpgrade);
        }

        [TestMethod]
        public void ASpecialistCardsPocketChangeKeepsItsPerfection()
        {
            var card = new SpecialistInstance(new Item
            {
                VNum = 901, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist, EquipmentSlot = EquipmentType.Sp
            })
            {
                Amount = 1,
                Upgrade = 7,
                SpStoneUpgrade = 3,
            };
            var inventoryItem = InventoryItemInstance.Create(card, _session.Character.CharacterId);
            inventoryItem.Type = NoscorePocketType.Equipment;

            var listed = inventoryItem.GeneratePocketChange(PocketType.Equipment, 4).IvnSubPackets.NotNull().Single();

            Assert.AreEqual((short)4, listed.Slot);
            Assert.AreEqual((short)7, listed.UpgradeDesign);
            Assert.AreEqual((byte)3, listed.SecondUpgrade);
        }

        [TestMethod]
        public void AMountIsListedWithOnlyItsSlotVnumAndAmount()
        {
            World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(
                new ItemInstance(new Item { VNum = 9149, Type = NoscorePocketType.Mount }) { Amount = 1 },
                _session.Character.CharacterId), NoscorePocketType.Mount, 0);

            PacketAssert.AreEqual(new IvnSubPacket
            {
                Slot = 0, VNum = 9149, RareAmount = 1, UpgradeDesign = null, SecondUpgrade = null, RuneLevel = null, ShellLevel = null,
            }, Pocket(PocketType.Mount).WireSubPackets.NotNull().Single());
        }

        [TestMethod]
        public void AnEtcItemIsListedWithThreeFields()
        {
            World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(
                new ItemInstance(new Item { VNum = 2025, Type = NoscorePocketType.Etc }) { Amount = 1 },
                _session.Character.CharacterId), NoscorePocketType.Etc, 0);

            PacketAssert.AreEqual(new IvnSubPacket
            {
                Slot = 0, VNum = 2025, RareAmount = 1, UpgradeDesign = null, SecondUpgrade = null, RuneLevel = null, ShellLevel = null,
            }, Pocket(PocketType.Etc).WireSubPackets.NotNull().Single());
        }

        [TestMethod]
        public void AnEtcItemsPocketChangeHasFourFields()
        {
            var item = new ItemInstance(new Item { VNum = 2025, Type = NoscorePocketType.Etc }) { Amount = 1 };

            PacketAssert.AreEqual(new IvnSubPacket
            {
                Slot = 3, VNum = 2025, RareAmount = 1, UpgradeDesign = 0, SecondUpgrade = null, RuneLevel = null, ShellLevel = null,
            }, PocketChange(PocketType.Etc, item.GenerateIvnSubPacket(PocketType.Etc, 3, OwnerId)));
        }

        [TestMethod]
        public void AMountsPocketChangeHasFourFields()
        {
            var mount = new ItemInstance(new Item { VNum = 9149, Type = NoscorePocketType.Mount }) { Amount = 1 };

            PacketAssert.AreEqual(new IvnSubPacket
            {
                Slot = 2, VNum = 9149, RareAmount = 1, UpgradeDesign = 0, SecondUpgrade = null, RuneLevel = null, ShellLevel = null,
            }, PocketChange(PocketType.Mount, mount.GenerateIvnSubPacket(PocketType.Mount, 2, OwnerId)));
        }

        [TestMethod]
        public void ASpecialistCardInItsOwnPocketIsListedWithFiveFields()
        {
            var card = new SpecialistInstance(new Item
            {
                VNum = 904, Type = NoscorePocketType.Specialist, ItemType = ItemType.Specialist, EquipmentSlot = EquipmentType.Sp
            })
            {
                Amount = 1,
                SpStoneUpgrade = 2,
            };

            PacketAssert.AreEqual(new IvnSubPacket
            {
                Slot = 0, VNum = 904, RareAmount = 0, UpgradeDesign = 0, SecondUpgrade = 2, RuneLevel = null, ShellLevel = null,
            }, PocketChange(PocketType.Specialist, card.GenerateIvnSubPacket(PocketType.Specialist, 0, OwnerId)));
        }

        private WearableInstance Wearable(Item item, System.Action<WearableInstance> setUp)
        {
            var wearable = new WearableInstance(item, NullLogger<WearableInstance>.Instance, World.LogLanguageLocalizer);
            setUp(wearable);
            return wearable;
        }

        private void Hold(IItemInstance item, NoscorePocketType pocket, short slot) =>
            Assert.AreEqual(1, World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(item, _session.Character.CharacterId), pocket, slot)?.Count);

        [TestMethod]
        public void AWeaponInTheBagShowsItsUpgrade()
        {
            Hold(Wearable(new Item { VNum = 1, Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon }, w => { w.Amount = 1; w.Rare = 3; w.Upgrade = 6; w.Design = 2; }), NoscorePocketType.Equipment, 1);

            var listed = Pocket(PocketType.Equipment).IvnSubPackets.NotNull().Single();

            Assert.AreEqual((short)1, listed.Slot);
            Assert.AreEqual((short)1, listed.VNum);
            Assert.AreEqual((short)3, listed.RareAmount);
            Assert.AreEqual((short)6, listed.UpgradeDesign);
        }

        [TestMethod]
        public void AColouredItemInTheBagShowsItsDesignInsteadOfItsUpgrade()
        {
            Hold(Wearable(new Item { VNum = 970, Type = NoscorePocketType.Equipment, ItemType = ItemType.Fashion, IsColored = true }, w => { w.Amount = 1; w.Upgrade = 6; w.Design = 2; }), NoscorePocketType.Equipment, 0);

            Assert.AreEqual((short)2, Pocket(PocketType.Equipment).IvnSubPackets.NotNull().Single().UpgradeDesign);
        }

        [TestMethod]
        public void StackablePocketsListTheAmount()
        {
            Hold(new ItemInstance(new Item { VNum = 1012, Type = NoscorePocketType.Main }) { Amount = 40 }, NoscorePocketType.Main, 1);
            Hold(new ItemInstance(new Item { VNum = 3117, Type = NoscorePocketType.Miniland }) { Amount = 1 }, NoscorePocketType.Miniland, 1);
            Hold(new ItemInstance(new Item { VNum = 4684, Type = NoscorePocketType.Raid }) { Amount = 2 }, NoscorePocketType.Raid, 0);

            Assert.AreEqual((short)40, Pocket(PocketType.Main).IvnSubPackets.NotNull().Single().RareAmount);
            Assert.AreEqual((short)1, Pocket(PocketType.Main).IvnSubPackets.NotNull().Single().Slot);
            Assert.AreEqual((short)3117, Pocket(PocketType.Miniland).IvnSubPackets.NotNull().Single().VNum);
            Assert.AreEqual((short)2, Pocket(PocketType.Raid).IvnSubPackets.NotNull().Single().RareAmount);
        }

        [TestMethod]
        public void ASpecialistCardInItsPocketIsListedWithItsUpgrades()
        {
            Hold(new SpecialistInstance(new Item
            {
                VNum = 904, Type = NoscorePocketType.Specialist, ItemType = ItemType.Specialist, EquipmentSlot = EquipmentType.Sp
            })
            {
                Amount = 1, Upgrade = 9, SpStoneUpgrade = 4
            }, NoscorePocketType.Specialist, 1);

            var listed = Pocket(PocketType.Specialist).IvnSubPackets.NotNull().Single();

            Assert.AreEqual((short)904, listed.VNum);
            Assert.AreEqual((short)9, listed.UpgradeDesign);
            Assert.AreEqual((byte)4, listed.SecondUpgrade);
        }

        [TestMethod]
        public void ACostumeIsListedInTheCostumePocket()
        {
            Hold(Wearable(new Item { VNum = 4064, Type = NoscorePocketType.Costume, ItemType = ItemType.Fashion }, w => { w.Amount = 1; w.Upgrade = 1; }), NoscorePocketType.Costume, 0);

            var listed = Pocket(PocketType.Costume).IvnSubPackets.NotNull().Single();

            Assert.AreEqual((short)4064, listed.VNum);
            Assert.AreEqual((short)0, listed.UpgradeDesign);
        }

        [TestMethod]
        public void ATimedCostumeNeverWornShowsItsWholeValidityInHours()
        {
            Hold(Wearable(new Item { VNum = 4178, Type = NoscorePocketType.Costume, ItemType = ItemType.Fashion, ItemValidTime = 720 * 3600 },
                w => w.Amount = 1), NoscorePocketType.Costume, 0);

            Assert.AreEqual((short)720, Pocket(PocketType.Costume).IvnSubPackets.NotNull().Single().UpgradeDesign);
        }

        [TestMethod]
        public void ATimedCostumeAlreadyWornShowsNoHours()
        {
            var costume = Wearable(new Item { VNum = 4178, Type = NoscorePocketType.Costume, ItemType = ItemType.Fashion, ItemValidTime = 720 * 3600 },
                w => { w.Amount = 1; w.ItemDeleteTime = NodaTime.Instant.FromUtc(2030, 1, 1, 0, 0); });

            Assert.AreEqual((short)0, costume.GenerateIvnSubPacket(PocketType.Costume, 2, OwnerId).UpgradeDesign);
        }

        [TestMethod]
        public void WornAndPartnerItemsAreNotListedInAnyPocket()
        {
            Hold(Wearable(new Item { VNum = 1, Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon, EquipmentSlot = EquipmentType.MainWeapon }, w => { w.Amount = 1; }),
                NoscorePocketType.Wear, (short)EquipmentType.MainWeapon);
            Hold(Wearable(new Item { VNum = 2, Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon, EquipmentSlot = EquipmentType.MainWeapon }, w => { w.Amount = 1; }),
                NoscorePocketType.FirstPartnerInventory, (short)EquipmentType.MainWeapon);

#pragma warning disable CS0618
            Assert.IsFalse(_session.Character.GenerateInv(NullLogger.Instance, World.LogLanguageLocalizer)
                .OfType<InvPacket>().Any(p => p.IvnSubPackets.NotNull().Count > 0));
#pragma warning restore CS0618
        }

        [TestMethod]
        public void ALimitedCostumeIsListedAsLimited()
        {
            var costume = new WearableInstance(new Item
            {
                VNum = 4115, Type = NoscorePocketType.Costume, ItemType = ItemType.Fashion, EquipmentSlot = EquipmentType.CostumeHat
            }, NullLogger<WearableInstance>.Instance, TestLocalizers.Log)
            {
                Amount = 1,
                IsLimited = true,
            };
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(costume, _session.Character.CharacterId), NoscorePocketType.Costume, 0);

            var listed = Pocket(PocketType.Costume).IvnSubPackets.NotNull().Single();

            Assert.AreEqual((short)4115, listed.VNum);
            Assert.IsTrue(listed.IsLimited);
        }

        [TestMethod]
        public void ALimitedMainItemIsListedAsLimitedAndAnOrdinaryOneIsNot()
        {
            World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(
                new ItemInstance(new Item { VNum = 1012, Type = NoscorePocketType.Main }) { Amount = 3, IsLimited = true },
                _session.Character.CharacterId), NoscorePocketType.Main, 0);
            World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(
                new ItemInstance(new Item { VNum = 1013, Type = NoscorePocketType.Main }) { Amount = 2 },
                _session.Character.CharacterId), NoscorePocketType.Main, 1);

            var listed = Pocket(PocketType.Main).IvnSubPackets.NotNull().ToDictionary(p => p.Slot);

            Assert.IsTrue(listed[0].IsLimited);
            Assert.IsFalse(listed[1].IsLimited);
        }

        [TestMethod]
        public void ALimitedItemsPocketChangeKeepsItsLimitedMark()
        {
            var item = new ItemInstance(new Item { VNum = 1012, Type = NoscorePocketType.Main }) { Amount = 3, IsLimited = true };

            Assert.IsTrue(item.GenerateIvnSubPacket(PocketType.Main, 4, OwnerId).IsLimited);
        }

        [TestMethod]
        public void ALimitedItemInAWarehouseIsListedAsLimited()
        {
            var item = new ItemInstance(new Item { VNum = 1012, Type = NoscorePocketType.Main }) { Amount = 3, IsLimited = true };

            Assert.IsTrue(item.GenerateWarehouseSubPacket(2).IsLimited);
        }

        [TestMethod]
        public void AWornLimitedCostumeHatIsSentAsLimitedInTheEquipmentList()
        {
            var hat = new WearableInstance(new Item
            {
                VNum = 4115, Type = NoscorePocketType.Costume, ItemType = ItemType.Fashion, EquipmentSlot = EquipmentType.CostumeHat
            }, NullLogger<WearableInstance>.Instance, TestLocalizers.Log)
            {
                Amount = 1,
                IsLimited = true,
            };
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(hat, _session.Character.CharacterId), NoscorePocketType.Wear, (short)EquipmentType.CostumeHat);

            var worn = _session.Character.GenerateEquipment().CostumeHat;

            Assert.AreEqual((short)4115, worn?.VNum);
            Assert.AreEqual(true, worn?.IsLimited);
        }

        [TestMethod]
        public void AWornSpecialistCardShowsItsPerfectionInTheEquipmentList()
        {
            var card = new SpecialistInstance(new Item
            {
                VNum = 913, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist, EquipmentSlot = EquipmentType.Sp
            })
            {
                Amount = 1,
                Upgrade = 13,
                SpStoneUpgrade = 8,
            };
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(card, _session.Character.CharacterId), NoscorePocketType.Wear, (short)EquipmentType.Sp);

            PacketAssert.AreEqual(new EquipmentSubPacket
            {
                EquipmentType = EquipmentType.Sp, VNum = 913, Rare = 0, Upgrade = 13, SecondUpgrade = 8,
            }, _session.Character.GenerateEquipment().Sp);
        }
    }
}
