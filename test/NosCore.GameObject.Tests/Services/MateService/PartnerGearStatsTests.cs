//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Services.SkillService;
using Moq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Algorithm.MateHpService;
using NosCore.Algorithm.MateMpService;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Mapping;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.CharacterService.Parts;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using WearableInstance = NosCore.GameObject.Services.ItemGenerationService.Item.WearableInstance;
using Item = NosCore.GameObject.Services.ItemGenerationService.Item.Item;

namespace NosCore.GameObject.Tests.Services.MateService
{
    [TestClass]
    public class PartnerGearStatsTests
    {
        private const short Weapon = 990;
        private const short Armour = 995;
        private const short Gloves = 996;
        private const short Card = 4818;
        private const short PlayersArmour = 98;
        private const int BareHp = 156;
        private const int ArmourHp = 300;

        private TestWorld World;
        private ClientSession _session;
        private ItemGenerationService _items;
        private GameObject.Services.MateService.Mate _partner;
        private MateComponentBundle _entity;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _items = World.CreateItemGenerator(new List<ItemDto>
            {
                new Item
                {
                    Type = NoscorePocketType.Equipment, VNum = Weapon, ItemType = ItemType.Weapon,
                    EquipmentSlot = EquipmentType.MainWeapon, DamageMinimum = 40, DamageMaximum = 60, HitRate = 20
                },
                new Item
                {
                    Type = NoscorePocketType.Equipment, VNum = Armour, ItemType = ItemType.Armor,
                    EquipmentSlot = EquipmentType.Armor, CloseDefence = 30, DistanceDefence = 25, MagicDefence = 15
                },
                new Item
                {
                    Type = NoscorePocketType.Equipment, VNum = Gloves, ItemType = ItemType.Fashion,
                    EquipmentSlot = EquipmentType.Gloves, WaterResistance = 84
                },
                new Item
                {
                    Type = NoscorePocketType.Equipment, VNum = Card, ItemType = ItemType.Specialist,
                    EquipmentSlot = EquipmentType.Sp, Element = ElementType.Dark, MagicDefence = 5,
                    FireResistance = 12, WaterResistance = 9, LightResistance = 9, DarkResistance = 12
                },
            });
            _partner = TestMates.Partner(_session.Character.CharacterId,
                gear: partner => partner.GearMadeFrom(_session.Character.Inventory).SelectMany(World.Create<ICardCatalog>().GetItemBCards));
            _partner.NpcMonster.Element = (byte)ElementType.Fire;
            _partner.NpcMonster.FireResistance = 3;
            _partner.DamageMinimum = 100;
            _partner.DamageMaximum = 120;
            _partner.MagicDefence = 50;
            _session.Character.Mates[_partner.MateTransportId] = _partner;
            await _partner.SpawnAsync(_session.Character, _session.Character.MapInstance, 5, 5,
                World.Create<PartnerSkillCatalog>());
            _entity = _partner.Entity.NotNull();
        }

        private void Wear(short vnum, EquipmentType slot) =>
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_items.Create(vnum, 1), _session.Character.CharacterId),
                NoscorePocketType.FirstPartnerInventory, (short)slot);

        private Packets.ServerPackets.Mates.ScnPacket Window() =>
            _partner.GenerateScn(_session.Character.Inventory, World.Create<PartnerSkillCatalog>());

        [TestMethod]
        public void APartnersWeaponAndArmourRaiseItsWindowAndItsBlows()
        {
            var before = World.Create<BattleStatsProvider>().GetStats(_entity);
            Wear(Weapon, EquipmentType.MainWeapon);
            Wear(Armour, EquipmentType.Armor);

            var after = World.Create<BattleStatsProvider>().GetStats(_entity);
            var window = Window();

            Assert.AreEqual((140, 180, 65), (window.MinimumAttack, window.MaximumAttack, window.MagicDefence));
            Assert.AreEqual((before.MinHit + 40, before.MaxHit + 60), (after.MinHit, after.MaxHit));
            Assert.AreEqual((before.MinDistance + 40, before.Defence + 30, before.MagicDefence + 15),
                (after.MinDistance, after.Defence, after.MagicDefence));
            Assert.AreEqual((before.ArmourDefence + 30, before.ArmourDistanceDefence + 25, before.ArmourMagicDefence + 15),
                (after.ArmourDefence, after.ArmourDistanceDefence, after.ArmourMagicDefence));
        }

        [TestMethod]
        public void APieceMadeFromAPlayersGearCountsWithItsValuesAndEffects()
        {
            var gear = (WearableInstance)_items.Create(Weapon, 1);
            gear.MadeFrom = new Item { VNum = 18, DamageMinimum = 200, DamageMaximum = 210 };
            var effect = new BCardDto { ItemVNum = 18 };
            World.Freeze<Mock<ICardCatalog>>().Setup(c => c.GetItemBCards(18)).Returns([effect]);
            World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(gear, _session.Character.CharacterId),
                NoscorePocketType.FirstPartnerInventory, (short)EquipmentType.MainWeapon);

            Assert.AreEqual((300, 330), (Window().MinimumAttack, Window().MaximumAttack));
            CollectionAssert.Contains(World.Create<LastingEffectService>().Of(_entity).Lines.ToList(), effect);
        }

        [TestMethod]
        public async Task ArmourThatRaisesTheMaximumHpDoesSoForThePartnerWearingIt()
        {
            await FullInArmourWorthMoreHpAsync();

            Assert.AreEqual((BareHp + ArmourHp, BareHp + ArmourHp), (_entity.MaxHp, _entity.Hp));
        }

        [TestMethod]
        public async Task ThatHpStaysWithThePartnerWhileItsOwnerRides()
        {
            await FullInArmourWorthMoreHpAsync();

            await _partner.WaitAwayAsync(_session.Character.MapInstance);
            await _partner.SpawnAsync(_session.Character, _session.Character.MapInstance, 5, 5, World.Create<PartnerSkillCatalog>());

            var entity = _partner.Entity.NotNull();
            Assert.AreEqual((BareHp + ArmourHp, BareHp + ArmourHp), (entity.MaxHp, entity.Hp));
        }

        [TestMethod]
        public async Task ThatHpIsBackWhenItsOwnerLogsInAgain()
        {
            await FullInArmourWorthMoreHpAsync();
            var part = new MatePart(TheRealMates());

            await part.SaveAsync(_session.Character);
            _session.Character.Mates.Clear();
            await part.LoadAsync(_session.Character);

            var loaded = _session.Character.Mates.Values.Single();
            Assert.AreEqual(loaded.LevelMaxHp + ArmourHp, loaded.MaxHp);
            Assert.AreEqual(BareHp + ArmourHp, loaded.Hp);
        }

        [TestMethod]
        public async Task APartnerStoredWithTooMuchHpIsLoadedFullInItsArmour()
        {
            await FullInArmourWorthMoreHpAsync();
            var row = GameObjectMapper.ToMateDto(_partner);
            row.Hp = 1_000_000;
            Assert.IsNotNull(await World.MateDao.TryInsertOrUpdateAsync(row));

            var loaded = (await TheRealMates().LoadAsync(_session.Character.CharacterId, _session.Character.Inventory)).Single();

            Assert.AreEqual(loaded.LevelMaxHp + ArmourHp, loaded.Hp);
        }

        [TestMethod]
        public async Task ANewPartnerStartsFullInTheArmourWaitingForIt()
        {
            await FullInArmourWorthMoreHpAsync();
            _session.Character.Mates.Clear();

            await TheRealMates().GiveAsync(_session.Character, (short)_partner.NpcMonster.NpcMonsterVNum, MateType.Partner, 1);

            var given = _session.Character.Mates.Values.Single();
            Assert.AreEqual(given.LevelMaxHp + ArmourHp, given.CurrentHp);
        }

        private GameObject.Services.MateService.MateService TheRealMates()
        {
            World.Inject<INpcMonsterCatalog>(new NpcMonsterCatalog([_partner.NpcMonster]));
            World.UseReal<IMateStatsService, MateStatsService>().UseReal<IMateHpService, MateHpService>().UseReal<IMateMpService, MateMpService>();
            return World.Create<GameObject.Services.MateService.MateService>();
        }

        [TestMethod]
        public async Task ThatHpStaysWithThePartnerWhileItWaitsAtHome()
        {
            await FullInArmourWorthMoreHpAsync();

            await _partner.DespawnAsync(_session.Character.MapInstance);
            Assert.IsTrue(_partner.TryGoHome());

            Assert.AreEqual((BareHp + ArmourHp, BareHp + ArmourHp), (_partner.MaxHp, _partner.CurrentHp));
        }

        [TestMethod]
        public async Task APartnerRestedAfterAFallHasTheHpOfItsArmour()
        {
            await FullInArmourWorthMoreHpAsync();
            await _partner.DespawnAsync(_session.Character.MapInstance);
            Assert.IsTrue(_partner.TryKnockOut(World.Clock.GetCurrentInstant()));

            Assert.IsTrue(_partner.TryRecover());

            Assert.AreEqual((BareHp + ArmourHp, BareHp + ArmourHp), (_partner.MaxHp, _partner.CurrentHp));
        }

        [TestMethod]
        public async Task ArmourTakenOffAWaitingPartnerTakesItsHpAlong()
        {
            await FullInArmourWorthMoreHpAsync();
            await _partner.DespawnAsync(_session.Character.MapInstance);

            await World.Create<PartnerEquipmentService>().RemoveAsync(_session.Character, EquipmentType.Armor, 1);

            Assert.AreEqual((BareHp, BareHp), (_partner.MaxHp, _partner.CurrentHp));
        }

        private async Task FullInArmourWorthMoreHpAsync()
        {
            World.Freeze<Mock<ICardCatalog>>().Setup(c => c.GetItemBCards(PlayersArmour)).Returns([new BCardDto
            {
                Type = BCardEffect.MaxHpmpMaximumHpIncreased.Type(), SubType = BCardEffect.MaxHpmpMaximumHpIncreased.SubType(), FirstData = ArmourHp
            }]);
            var armour = (WearableInstance)_items.Create(Armour, 1);
            armour.MadeFrom = new Item { VNum = PlayersArmour };
            World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(armour, _session.Character.CharacterId),
                NoscorePocketType.FirstPartnerInventory, (short)EquipmentType.Armor);
            await World.Create<MateVitalityService>().RefreshAsync(_entity);
            _partner.Refill();
        }

        [TestMethod]
        public void APartnersGlovesAddTheirResistance()
        {
            Wear(Gloves, EquipmentType.Gloves);

            Assert.AreEqual(84, Window().WaterResistance);
            Assert.AreEqual(84, World.Create<BattleStatsProvider>().GetStats(_entity).WaterResistance);
        }

        [TestMethod]
        public void AWornCardCountsOnlyWhileThePartnerIsTransformed()
        {
            Wear(Card, EquipmentType.Sp);
            var untransformed = Window();

            _partner.SpecialistMorph = 2367;
            var transformed = Window();
            var stats = World.Create<BattleStatsProvider>().GetStats(_entity);

            Assert.AreEqual(((byte)ElementType.Fire, 3, 0), (untransformed.Element, untransformed.FireResistance, untransformed.DarkResistance));
            Assert.AreEqual(((byte)ElementType.Dark, 15, 9, 9, 12, 55),
                (transformed.Element, transformed.FireResistance, transformed.WaterResistance, transformed.LightResistance,
                    transformed.DarkResistance, transformed.MagicDefence));
            Assert.AreEqual(((byte)ElementType.Dark, 15, 12), (stats.Element, stats.FireResistance, stats.DarkResistance));
        }

        [TestMethod]
        public void APetKeepsItsOwnStats()
        {
            var pet = TestMates.Pet(_session.Character.CharacterId);

            Assert.AreEqual(GameObject.Services.EquipmentService.EquipmentStats.None, pet.GearStats(_session.Character.Inventory));
        }
    }
}
