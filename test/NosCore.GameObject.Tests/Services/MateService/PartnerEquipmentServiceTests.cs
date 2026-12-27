//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using WearableInstance = NosCore.GameObject.Services.ItemGenerationService.Item.WearableInstance;
using Item = NosCore.GameObject.Services.ItemGenerationService.Item.Item;

namespace NosCore.GameObject.Tests.Services.MateService
{
    [TestClass]
    public class PartnerEquipmentServiceTests
    {
        private TestWorld World;
        private const short PartnerWeapon = 990;
        private const short PartnerArmor = 995;
        private const short Gloves = 3;
        private const short PlayerWeapon = 1;
        private const short HighLevelGloves = 4;
        private const short ChampionGloves = 5;
        private const short MagicPartnerArmor = 996;
        private const short RangedPartnerCard = 4802;

        private ClientSession _session;
        private ItemGenerationService _items;
        private GameObject.Services.MateService.Mate _partner;
        private PartnerEquipmentService _service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _service = World.UseReal<IPartnerSpecialistService, PartnerSpecialistService>().Create<PartnerEquipmentService>();
            _items = World.CreateItemGenerator(new List<ItemDto>
            {
                new Item { Type = NoscorePocketType.Equipment, VNum = PlayerWeapon, ItemType = ItemType.Weapon },
                new Item
                {
                    Type = NoscorePocketType.Equipment, VNum = PartnerWeapon, ItemType = ItemType.Weapon,
                    EquipmentSlot = EquipmentType.MainWeapon, ItemSubType = 12
                },
                new Item
                {
                    Type = NoscorePocketType.Equipment, VNum = PartnerArmor, ItemType = ItemType.Armor,
                    EquipmentSlot = EquipmentType.Armor, ItemSubType = 4
                },
                new Item
                {
                    Type = NoscorePocketType.Equipment, VNum = MagicPartnerArmor, ItemType = ItemType.Armor,
                    EquipmentSlot = EquipmentType.Armor, ItemSubType = 4, AttackType = AttackType.Magical
                },
                new Item
                {
                    Type = NoscorePocketType.Equipment, VNum = RangedPartnerCard, ItemType = ItemType.Specialist,
                    EquipmentSlot = EquipmentType.Sp, ItemSubType = 4, AttackType = AttackType.Ranged
                },
                new Item
                {
                    Type = NoscorePocketType.Equipment, VNum = Gloves, ItemType = ItemType.Fashion,
                    EquipmentSlot = EquipmentType.Gloves
                },
                new Item
                {
                    Type = NoscorePocketType.Equipment, VNum = HighLevelGloves, ItemType = ItemType.Fashion,
                    EquipmentSlot = EquipmentType.Gloves, LevelMinimum = 50
                },
                new Item
                {
                    Type = NoscorePocketType.Equipment, VNum = ChampionGloves, ItemType = ItemType.Fashion,
                    EquipmentSlot = EquipmentType.Gloves, LevelMinimum = 25, IsHeroic = true
                }
            });
            _partner = TestMates.Partner(_session.Character.CharacterId);
            _session.Character.Mates[_partner.MateTransportId] = _partner;
        }

        private void InEquipment(short vnum, short slot) =>
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_items.Create(vnum, 1), _session.Character.CharacterId),
                NoscorePocketType.Equipment, slot);

        private InventoryItemInstance? Worn(EquipmentType slot) =>
            _session.Character.Inventory.LoadBySlotAndType(slot, NoscorePocketType.FirstPartnerInventory);

        [TestMethod]
        public async Task APartnerWeaponGoesIntoTheFirstPartnersPocket()
        {
            InEquipment(PartnerWeapon, 0);

            await _service.WearAsync(_session.Character, NoscorePocketType.Equipment, 0, 1);

            Assert.AreEqual(PartnerWeapon, Worn(EquipmentType.MainWeapon)?.ItemInstance.ItemVNum);
            Assert.IsNull(_session.Character.Inventory.LoadBySlotAndType(0, NoscorePocketType.Equipment));
            var scn = _session.LastPackets.OfType<ScnPacket>().Single();
            Assert.AreEqual(PartnerWeapon, scn.WeaponInstanceDetails.NotNull().ItemId);
            Assert.IsNull(scn.ArmorInstanceDetails);
        }

        [TestMethod]
        [DataRow((byte)4, NoscorePocketType.FourthPartnerInventory)]
        [DataRow((byte)12, NoscorePocketType.TwelfthPartnerInventory)]
        public async Task APartnerInAnExtraSlotWearsItsGearAndTakesItOff(byte partnerSlot, NoscorePocketType pocket)
        {
            _partner.PetSlot = (byte)(partnerSlot - 1);
            InEquipment(PartnerWeapon, 0);

            await _service.WearAsync(_session.Character, NoscorePocketType.Equipment, 0, partnerSlot);

            var worn = _session.Character.Inventory.LoadBySlotAndType(EquipmentType.MainWeapon, pocket);
            Assert.AreEqual(PartnerWeapon, worn?.ItemInstance.ItemVNum);
            Assert.IsNotNull(_session.LastPackets.OfType<ScnPacket>().Single().WeaponInstanceDetails);

            await _service.RemoveAsync(_session.Character, EquipmentType.MainWeapon, partnerSlot);

            Assert.IsNotNull(_session.Character.Inventory.LoadBySlotAndType(0, NoscorePocketType.Equipment));
        }

        [TestMethod]
        public async Task APieceMadeFromGearAboveThePartnersLevelIsRefused()
        {
            InEquipment(PartnerWeapon, 0);
            var weapon = (WearableInstance)_session.Character.Inventory.LoadBySlotAndType(0, NoscorePocketType.Equipment).NotNull().ItemInstance;
            weapon.MadeFrom = new Item { VNum = 18, LevelMinimum = (byte)(_partner.Level + 1) };

            await _service.WearAsync(_session.Character, NoscorePocketType.Equipment, 0, 1);

            Assert.IsNull(Worn(EquipmentType.MainWeapon));
        }

        [TestMethod]
        public async Task WearingOverAPieceSwapsItBackIntoTheBag()
        {
            InEquipment(PartnerArmor, 0);
            InEquipment(PartnerArmor, 1);
            await _service.WearAsync(_session.Character, NoscorePocketType.Equipment, 0, 1);
            var first = Worn(EquipmentType.Armor).NotNull().ItemInstance.Id;

            await _service.WearAsync(_session.Character, NoscorePocketType.Equipment, 1, 1);

            Assert.AreNotEqual(first, Worn(EquipmentType.Armor).NotNull().ItemInstance.Id);
            Assert.AreEqual(first,
                _session.Character.Inventory.LoadBySlotAndType(1, NoscorePocketType.Equipment).NotNull().ItemInstance.Id);
        }

        [TestMethod]
        public async Task GlovesFitAnyPartner()
        {
            InEquipment(Gloves, 0);

            await _service.WearAsync(_session.Character, NoscorePocketType.Equipment, 0, 1);

            Assert.IsNotNull(Worn(EquipmentType.Gloves));
        }

        [TestMethod]
        public async Task APlayersWeaponIsRefused()
        {
            InEquipment(PlayerWeapon, 0);

            await _service.WearAsync(_session.Character, NoscorePocketType.Equipment, 0, 1);

            Assert.IsNull(Worn(EquipmentType.MainWeapon));
            PacketAssert.AreEqual(I18NPackets.Msgi(MessageType.Default, Game18NConstString.PartnerCanNotUseThatEquipment),
                _session.LastPackets.OfType<MsgiPacket>().Single());
            PacketAssert.AreEqual(_session.Character.GenerateSayi(SayColorType.Red, Game18NConstString.PartnerCanNotUseThatEquipment),
                _session.LastPackets.OfType<SayiPacket>().Single());
        }

        [TestMethod]
        public async Task GearAboveThePartnersLevelIsRefused()
        {
            InEquipment(HighLevelGloves, 0);

            await _service.WearAsync(_session.Character, NoscorePocketType.Equipment, 0, 1);

            Assert.IsNull(Worn(EquipmentType.Gloves));
            Assert.AreEqual(Game18NConstString.PartnerLevelInsufficient,
                _session.LastPackets.OfType<SayiPacket>().Single().Message);
        }

        [TestMethod]
        [DataRow(1, 25, true)]
        [DataRow(99, 24, false)]
        public async Task ChampionGearGoesByTheOwnersChampionLevel(int partnerLevel, int championLevel, bool worn)
        {
            _partner.Level = (byte)partnerLevel;
            _session.Character.HeroLevel = (byte)championLevel;
            InEquipment(ChampionGloves, 0);

            await _service.WearAsync(_session.Character, NoscorePocketType.Equipment, 0, 1);

            Assert.AreEqual(worn, Worn(EquipmentType.Gloves) != null);
        }

        [TestMethod]
        public async Task ArmourMadeForAnotherAttackTypeIsRefused()
        {
            InEquipment(MagicPartnerArmor, 0);

            await _service.WearAsync(_session.Character, NoscorePocketType.Equipment, 0, 1);

            Assert.IsNull(Worn(EquipmentType.Armor));
            Assert.AreEqual(Game18NConstString.PartnerCanNotUseThatEquipment,
                _session.LastPackets.OfType<SayiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task ASpecialistCardMadeForAnotherAttackTypeIsRefused()
        {
            InEquipment(RangedPartnerCard, 0);

            await _service.WearAsync(_session.Character, NoscorePocketType.Equipment, 0, 1);

            Assert.IsNull(Worn(EquipmentType.Sp));
            Assert.AreEqual(Game18NConstString.PartnerCanNotUseThatEquipment,
                _session.LastPackets.OfType<SayiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task ASpecialistCardMadeForThePartnersAttackTypeIsWorn()
        {
            _partner.NpcMonster.AttackClass = (byte)AttackType.Ranged;
            InEquipment(RangedPartnerCard, 0);

            await _service.WearAsync(_session.Character, NoscorePocketType.Equipment, 0, 1);

            Assert.AreEqual(RangedPartnerCard, Worn(EquipmentType.Sp)?.ItemInstance.ItemVNum);
        }

        [TestMethod]
        public async Task ASpecialistCardIsWornStraightFromTheCardInventory()
        {
            _partner.NpcMonster.AttackClass = (byte)AttackType.Ranged;
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_items.Create(RangedPartnerCard, 1), _session.Character.CharacterId),
                NoscorePocketType.Specialist, 0);

            await _service.WearAsync(_session.Character, NoscorePocketType.Specialist, 0, 1);

            Assert.AreEqual(RangedPartnerCard, Worn(EquipmentType.Sp)?.ItemInstance.ItemVNum);
            Assert.IsNull(_session.Character.Inventory.LoadBySlotAndType(0, NoscorePocketType.Specialist));
        }

        [TestMethod]
        public async Task ASpecialistCardIsRefusedToAPartnerLeftAtHome()
        {
            _partner.NpcMonster.AttackClass = (byte)AttackType.Ranged;
            _partner.IsTeamMember = false;
            InEquipment(RangedPartnerCard, 0);

            await _service.WearAsync(_session.Character, NoscorePocketType.Equipment, 0, 1);

            Assert.IsNull(Worn(EquipmentType.Sp));
            Assert.AreEqual(Game18NConstString.SpecialistCardEquippedOnlyIfParterAccompanyingPlayer,
                _session.LastPackets.OfType<SayiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task ASpecialistCardCannotBePutOnInCombat()
        {
            _partner.NpcMonster.AttackClass = (byte)AttackType.Ranged;
            InEquipment(RangedPartnerCard, 0);
            _session.Character.LastAttack = World.Clock.GetCurrentInstant();

            await _service.WearAsync(_session.Character, NoscorePocketType.Equipment, 0, 1);

            Assert.IsNull(Worn(EquipmentType.Sp));
            Assert.AreEqual(Game18NConstString.SpecialistParterCardCannotBeChangedWhileCombact,
                _session.LastPackets.OfType<SayiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task ASpecialistCardCannotBeTakenOffInCombat()
        {
            _partner.NpcMonster.AttackClass = (byte)AttackType.Ranged;
            InEquipment(RangedPartnerCard, 0);
            await _service.WearAsync(_session.Character, NoscorePocketType.Equipment, 0, 1);
            _session.Character.LastDamaged = World.Clock.GetCurrentInstant();

            await _service.RemoveAsync(_session.Character, EquipmentType.Sp, 1);

            Assert.IsNotNull(Worn(EquipmentType.Sp));
            Assert.AreEqual(Game18NConstString.SpecialistParterCardCannotBeChangedWhileCombact,
                _session.LastPackets.OfType<SayiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task OtherGearCanBeChangedInCombat()
        {
            InEquipment(PartnerWeapon, 0);
            _session.Character.LastAttack = World.Clock.GetCurrentInstant();

            await _service.WearAsync(_session.Character, NoscorePocketType.Equipment, 0, 1);

            Assert.AreEqual(PartnerWeapon, Worn(EquipmentType.MainWeapon)?.ItemInstance.ItemVNum);
        }

        [TestMethod]
        public async Task AnUnknownPartnerSlotDoesNothing()
        {
            InEquipment(PartnerWeapon, 0);

            await _service.WearAsync(_session.Character, NoscorePocketType.Equipment, 0, 2);

            Assert.IsNotNull(_session.Character.Inventory.LoadBySlotAndType(0, NoscorePocketType.Equipment));
            Assert.AreEqual(0, _session.LastPackets.Count);
        }

        [TestMethod]
        public async Task RemovingPutsThePieceBackInTheBag()
        {
            InEquipment(PartnerWeapon, 0);
            await _service.WearAsync(_session.Character, NoscorePocketType.Equipment, 0, 1);

            await _service.RemoveAsync(_session.Character, EquipmentType.MainWeapon, 1);

            Assert.IsNull(Worn(EquipmentType.MainWeapon));
            Assert.AreEqual(PartnerWeapon,
                _session.Character.Inventory.LoadBySlotAndType(0, NoscorePocketType.Equipment).NotNull().ItemInstance.ItemVNum);
            Assert.IsNull(_session.LastPackets.OfType<ScnPacket>().Last().WeaponInstanceDetails);
        }

        [TestMethod]
        public async Task RemovingWithAFullBagKeepsThePieceOn()
        {
            InEquipment(PartnerWeapon, 0);
            await _service.WearAsync(_session.Character, NoscorePocketType.Equipment, 0, 1);
            InEquipment(Gloves, 0);
            InEquipment(Gloves, 1);

            await _service.RemoveAsync(_session.Character, EquipmentType.MainWeapon, 1);

            Assert.IsNotNull(Worn(EquipmentType.MainWeapon));
            Assert.AreEqual(Game18NConstString.NotEnoughSpace, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
        }
    }
}
