//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Moq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.TransformationService;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Data.Enumerations.Buff;
using NodaTime;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.PacketHandlers.Inventory;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD;
using SpecLight;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Inventory
{
    [TestClass]
    public class RemovePacketHandlerTests : SpecBase
    {
        private RemovePacketHandler RemovePacketHandler;

        [TestInitialize]
        public override async Task SetupAsync()
        {
            DefaultItems.Add(new Item { Type = NoscorePocketType.Equipment, VNum = FairyVNum, ItemType = ItemType.Jewelery, EquipmentSlot = EquipmentType.Fairy });
            await base.SetupAsync();
            World.UseReal<IUnequipService, UnequipService>();
            RemovePacketHandler = World.Create<RemovePacketHandler>();
        }

        [TestMethod]
        public async Task RemovingEquippedWeaponShouldMoveToEquipmentPocket()
        {
            await new Spec("Removing equipped weapon should move to equipment pocket")
                .Given(CharacterHasWeaponEquipped)
                .WhenAsync(RemovingMainWeapon)
                .Then(WeaponShouldBeInEquipmentPocket)
                .And(WeaponSlotShouldBeEmpty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RemovingNonExistentItemShouldDoNothing()
        {
            await new Spec("Removing non existent item should do nothing")
                .WhenAsync(RemovingMainWeapon)
                .Then(InventoryShouldBeEmpty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RemovingEquippedArmorShouldWork()
        {
            await new Spec("Removing equipped armor should work")
                .Given(CharacterHasArmorEquipped)
                .WhenAsync(RemovingArmor)
                .Then(ArmorShouldBeInEquipmentPocket)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RemovingItemWithFullInventoryShouldShowNotEnoughSpaceMessage()
        {
            await new Spec("Removing item with full inventory should show not enough space message")
                .Given(CharacterHasWeaponEquipped)
                .And(EquipmentInventoryIsFull)
                .WhenAsync(RemovingMainWeapon)
                .Then(ShouldReceiveNotEnoughSpaceMessage)
                .And(WeaponShouldStillBeEquipped)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RemovingEquippedItemShouldSendPocketChangePacket()
        {
            await new Spec("Removing equipped item should send pocket change packet")
                .Given(CharacterHasWeaponEquipped)
                .WhenAsync(RemovingMainWeapon)
                .Then(ShouldReceivePocketChangePacket)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RemovingTheSpecialistCardWhileRidingInItShouldKeepItWorn()
        {
            await new Spec("Removing the specialist card while riding in it should keep it worn")
                .Given(CharacterIsTransformedWithASpecialistCard)
                .And(CharacterIsOnAMount)
                .WhenAsync(RemovingTheSpecialistCard)
                .Then(SpecialistCardShouldStillBeWorn)
                .And(CharacterShouldStillBeTransformed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RemovingTheSpecialistCardDuringTheSideEffectShouldKeepItWorn()
        {
            await new Spec("Removing the specialist card during the side effect should keep it worn")
                .Given(CharacterIsTransformedWithASpecialistCard)
                .And(TheSideEffectLocksTheCardForTwentySeconds)
                .WhenAsync(RemovingTheSpecialistCard)
                .Then(SpecialistCardShouldStillBeWorn)
                .And(ShouldBeToldTheCardIsLockedFor_Seconds, 20)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RemovingTheFairyDuringAFairyBoosterShouldKeepItWorn()
        {
            await new Spec("Removing the fairy during a Fairy Booster should keep it worn")
                .Given(CharacterHasAFairyEquipped)
                .And(CharacterHoldsTheFairyBooster)
                .WhenAsync(RemovingTheFairy)
                .Then(FairyShouldStillBeWorn)
                .And(ShouldBeToldTheBoostedFairyCannotComeOff)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RemovingTheFairyUnderAnotherBuffShouldTakeItOff()
        {
            await new Spec("Removing the fairy under another buff should take it off")
                .Given(CharacterHasAFairyEquipped)
                .And(CharacterHoldsAnotherBuff)
                .WhenAsync(RemovingTheFairy)
                .Then(FairySlotShouldBeEmpty)
                .ExecuteAsync();
        }

        private const short FairyBoosterCardId = 131;
        private const short FairyVNum = 254;

        private void CharacterHasAFairyEquipped()
        {
            var fairy = ItemProvider.Create(FairyVNum, 1);
            Session.Character.InventoryService.AddItemToPocket(
                InventoryItemInstance.Create(fairy, Session.Character.CharacterId),
                NoscorePocketType.Wear, (short)EquipmentType.Fairy);
        }

        private void CharacterHoldsTheFairyBooster() => CharacterHoldsBuff(FairyBoosterCardId);

        private void CharacterHoldsAnotherBuff() => CharacterHoldsBuff(FairyBoosterCardId + 1);

        private void CharacterHoldsBuff(short cardId)
        {
            World.Freeze<Mock<IBuffService>>()
                .Setup(s => s.GetActiveBuffs(It.IsAny<IAliveEntity>()))
                .Returns([new BuffInstance(cardId, BuffType.Good, null, Instant.MinValue, Instant.MaxValue, [])]);
            World.Freeze<Mock<ICardCatalog>>()
                .Setup(c => c.IsGrantedBy(FairyBoosterCardId, ItemEffectType.FairyBooster)).Returns(true);
            World.UseReal<IUnequipService, UnequipService>();
            RemovePacketHandler = World.Create<RemovePacketHandler>();
        }

        private async Task RemovingTheFairy()
        {
            await RemovePacketHandler.ExecuteAsync(new RemovePacket
            {
                InventorySlot = EquipmentType.Fairy
            }, Session);
        }

        private void FairyShouldStillBeWorn() =>
            Assert.IsNotNull(Session.Character.InventoryService.LoadBySlotAndType((short)EquipmentType.Fairy, NoscorePocketType.Wear));

        private void FairySlotShouldBeEmpty() =>
            Assert.IsNull(Session.Character.InventoryService.LoadBySlotAndType((short)EquipmentType.Fairy, NoscorePocketType.Wear));

        private void ShouldBeToldTheBoostedFairyCannotComeOff() =>
            PacketAssert.AreEqual(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CannotUnequipWhileFairyBoosted),
                Session.LastPackets.OfType<MsgiPacket>().Single());

        private void TheSideEffectLocksTheCardForTwentySeconds()
        {
            Session.Character.UseSp = false;
            World.Freeze<Mock<ISpecialistTransformationService>>()
                .Setup(s => s.TakeOffCardAsync(Session))
                .ReturnsAsync(new SpecialistTransformationResult(new SpecialistCardLocked(20)));
            RemovePacketHandler = World.Create<RemovePacketHandler>();
        }

        private void ShouldBeToldTheCardIsLockedFor_Seconds(int seconds) =>
            PacketAssert.AreEqual(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CantRemoveSpecialistWithSideEffect, 4, seconds),
                Session.LastPackets.OfType<MsgiPacket>().Single());

        private void CharacterIsTransformedWithASpecialistCard()
        {
            var card = new SpecialistInstance(new Item { VNum = 912, ItemType = ItemType.Specialist, EquipmentSlot = EquipmentType.Sp });
            var worn = InventoryItemInstance.Create(card, Session.Character.CharacterId);
            worn.Type = NoscorePocketType.Wear;
            worn.Slot = (short)EquipmentType.Sp;
            Session.Character.InventoryService[worn.ItemInstanceId] = worn;
            Session.Character.UseSp = true;
        }

        private void CharacterIsOnAMount()
        {
            Session.Character.IsVehicled = true;
        }

        private async Task RemovingTheSpecialistCard()
        {
            await RemovePacketHandler.ExecuteAsync(new RemovePacket
            {
                InventorySlot = EquipmentType.Sp
            }, Session);
        }

        private void SpecialistCardShouldStillBeWorn()
        {
            var item = Session.Character.InventoryService.LoadBySlotAndType(
                (short)EquipmentType.Sp, NoscorePocketType.Wear);
            Assert.IsNotNull(item);
            Assert.AreEqual(912, item.ItemInstance.ItemVNum);
        }

        private void CharacterShouldStillBeTransformed()
        {
            Assert.IsTrue(Session.Character.UseSp);
        }

        private void CharacterHasWeaponEquipped()
        {
            var item = ItemProvider.Create(1, 1);
            Session.Character.InventoryService.AddItemToPocket(
                InventoryItemInstance.Create(item, Session.Character.CharacterId),
                NoscorePocketType.Wear, (short)EquipmentType.MainWeapon);
        }

        private void CharacterHasArmorEquipped()
        {
            var item = ItemProvider.Create(1, 1);
            Session.Character.InventoryService.AddItemToPocket(
                InventoryItemInstance.Create(item, Session.Character.CharacterId),
                NoscorePocketType.Wear, (short)EquipmentType.Armor);
        }

        private void EquipmentInventoryIsFull()
        {
            for (short i = 0; i < World.WorldConfiguration.Value.BackpackSize; i++)
            {
                var item = ItemProvider.Create(1, 1);
                Session.Character.InventoryService.AddItemToPocket(
                    InventoryItemInstance.Create(item, Session.Character.CharacterId),
                    NoscorePocketType.Equipment, i);
            }
        }

        private async Task RemovingMainWeapon()
        {
            await RemovePacketHandler.ExecuteAsync(new RemovePacket
            {
                InventorySlot = EquipmentType.MainWeapon
            }, Session);
        }

        private async Task RemovingArmor()
        {
            await RemovePacketHandler.ExecuteAsync(new RemovePacket
            {
                InventorySlot = EquipmentType.Armor
            }, Session);
        }

        private void WeaponShouldBeInEquipmentPocket()
        {
            var item = Session.Character.InventoryService.FirstOrDefault(i =>
                i.Value.Type == NoscorePocketType.Equipment);
            Assert.IsNotNull(item.Value);
            Assert.AreEqual(1, item.Value.ItemInstance.ItemVNum);
        }

        private void ArmorShouldBeInEquipmentPocket()
        {
            var item = Session.Character.InventoryService.FirstOrDefault(i =>
                i.Value.Type == NoscorePocketType.Equipment);
            Assert.IsNotNull(item.Value);
            Assert.AreEqual(1, item.Value.ItemInstance.ItemVNum);
        }

        private void WeaponSlotShouldBeEmpty()
        {
            var item = Session.Character.InventoryService.LoadBySlotAndType(
                (short)EquipmentType.MainWeapon, NoscorePocketType.Wear);
            Assert.IsNull(item);
        }

        private void WeaponShouldStillBeEquipped()
        {
            var item = Session.Character.InventoryService.LoadBySlotAndType(
                (short)EquipmentType.MainWeapon, NoscorePocketType.Wear);
            Assert.IsNotNull(item);
            Assert.AreEqual(1, item.ItemInstance.ItemVNum);
        }

        private void ShouldReceiveNotEnoughSpaceMessage()
        {
            var packet = GetLastPacket<MsgiPacket>();
            Assert.IsNotNull(packet);
            Assert.AreEqual(Game18NConstString.NotEnoughSpace, packet.Message);
        }

        private void ShouldReceivePocketChangePacket()
        {
            var packet = GetLastPacket<IvnPacket>();
            Assert.IsNotNull(packet);
        }
    }
}
