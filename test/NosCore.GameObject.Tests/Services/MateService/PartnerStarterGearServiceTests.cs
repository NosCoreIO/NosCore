//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Tests.Shared;
using Item = NosCore.GameObject.Services.ItemGenerationService.Item.Item;

namespace NosCore.GameObject.Tests.Services.MateService
{
    [TestClass]
    public class PartnerStarterGearServiceTests
    {
        private const short MeleeWeapon = 990;
        private const short RangedWeapon = 991;
        private const short RangedArmour = 996;
        private const short ChampionWeapon = 100;

        // Bob's monster entry: a level 24 archer whose weapon and armour are level 15.
        private static readonly NpcMonsterDto Archer = new()
        {
            NpcMonsterVNum = 317, Level = 24, Race = 3, AttackClass = (byte)AttackType.Ranged,
            PetInfoVal1 = 8, PetInfoVal2 = 12, PetInfoVal3 = 6,
            DamageMinimum = 97, DamageMaximum = 129, Concentrate = 142, CriticalChance = 4, CriticalRate = 70,
            CloseDefence = 57, DistanceDefence = 63, MagicDefence = 56, DefenceDodge = 113, DistanceDefenceDodge = 113
        };

        private TestWorld World;
        private ClientSession _session;
        private PartnerStarterGearService _service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            var items = new List<ItemDto>
            {
                Gear(ChampionWeapon, EquipmentType.MainWeapon, AttackType.Ranged, true),
                Gear(MeleeWeapon, EquipmentType.MainWeapon, AttackType.Melee),
                Gear(RangedWeapon, EquipmentType.MainWeapon, AttackType.Ranged),
                Gear(RangedArmour, EquipmentType.Armor, AttackType.Ranged)
            };
            World.Inject<IItemCatalog>(new ItemCatalog(items));
            World.Inject<IItemGenerationService>(World.CreateItemGenerator(items));
            World.UseReal<IMateStatsService, MateStatsService>().UseReal<IMateService, GameObject.Services.MateService.MateService>();
            _service = World.Create<PartnerStarterGearService>();
        }

        private static ItemDto Gear(short vNum, EquipmentType slot, AttackType attackType, bool heroic = false) => new Item
        {
            VNum = vNum, Type = NoscorePocketType.Equipment, EquipmentSlot = slot, AttackType = attackType, IsHeroic = heroic,
            ItemType = slot == EquipmentType.Armor ? ItemType.Armor : ItemType.Weapon,
            ItemSubType = (byte)(slot == EquipmentType.Armor ? 4 : 12)
        };

        private Mate Partner(byte level) => World.Create<IMateService>().Adopt(
            new MateDto { VNum = 317, MateType = MateType.Partner, Level = level }, Archer, [], _session.Character.Inventory);

        private ScnPacket Window(Mate partner) => partner.GenerateScn(_session.Character.Inventory, World.Create<PartnerSkillCatalog>());

        [TestMethod]
        public void APartnerStartsWithThePlainGearOfItsAttackType()
        {
            var partner = Partner(24);

            _service.Dress(_session.Character, partner);

            var window = Window(partner);
            Assert.AreEqual(RangedWeapon, window.WeaponInstanceDetails?.ItemId);
            Assert.AreEqual(RangedArmour, window.ArmorInstanceDetails?.ItemId);
        }

        [TestMethod]
        [DataRow((byte)24, 124, 156, 196, 66, 140, 77, 63)]
        [DataRow((byte)28, 133, 165, 214, 70, 149, 81, 66)]
        [DataRow((byte)33, 144, 176, 236, 74, 160, 87, 70)]
        public void APartnerGrowsAndItsGearKeepsItsWorth(byte level, int minimum, int maximum, int hitRate, int close, int dodge,
            int distance, int magic)
        {
            var partner = Partner(level);

            _service.Dress(_session.Character, partner);

            var window = Window(partner);
            Assert.AreEqual((minimum, maximum, hitRate), (window.MinimumAttack, window.MaximumAttack, window.Precision));
            Assert.AreEqual((4, 70), (window.CriticalRate, window.CriticalDamageRate));
            Assert.AreEqual((close, dodge, distance, dodge, magic),
                (window.Defence, window.DefenceDodge, window.DistanceDefence, window.DistanceDodge, window.MagicDefence));
        }

        [TestMethod]
        public void APartnerWithNothingWornAlwaysHitsTheSameAndNeverCritically()
        {
            var window = Window(Partner(24));

            Assert.AreEqual(window.MinimumAttack, window.MaximumAttack);
            Assert.AreEqual((0, 0), (window.CriticalRate, window.CriticalDamageRate));
        }

        [TestMethod]
        public void APartnerInAnExtraSlotGetsItsGearToo()
        {
            var partner = Partner(24);
            partner.PetSlot = 3;

            _service.Dress(_session.Character, partner);

            CollectionAssert.AreEquivalent(new short[] { RangedWeapon, RangedArmour },
                _session.Character.Inventory.Values.Where(i => i.Type == NoscorePocketType.FourthPartnerInventory)
                    .Select(i => i.ItemInstance.ItemVNum).ToArray());
        }
    }
}
