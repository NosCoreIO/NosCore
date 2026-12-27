//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.RuneCarvingService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.UpgradeService
{
    [TestClass]
    public class RuneCarvingOperationTests
    {
        private static readonly RuneCarvingService Rules = new();

        private RuneBench _bench;
        private IReadOnlyList<IPacket> _result;

        [TestInitialize]
        public async Task SetupAsync() => _bench = await RuneBench.CreateAsync();

        [TestMethod]
        public async Task ASuccessCarvesARuneAndBindsTheGear()
        {
            _bench.WithGear().WithMaterials().Rolling(0);

            await SendAsync<RuneCarvingOperation>();

            CollectionAssert.AreEqual(new[] { new CarvedRune(RuneType.WeaponAttackIncreased, 1, true) }, _bench.Gear.Runes);
            Assert.AreEqual(_bench.CharacterId, _bench.Gear.BoundCharacterId);
            Assert.AreEqual(100_000_000 - Rules.GetGoldCost(0), _bench.Session.Character.Gold);
            Assert.AreEqual(100 - Rules.GetMaterialCost(RuneGear.Weapon, 0, RuneCarvingMaterial.LoaRunicPowder),
                _bench.Count(MaterialType.LoaRunicPowder));
            PacketAssert.AreEqual(new RuSucPacket
            {
                IsUpgrade = false,
                Rune = new EInfoRuneSubPacket { Type = 3, SubType = 0, FirstData = 20, Level = 1, IsNewest = true },
                Message = Game18NConstString.RuneUpgraded, ItemVNum = RuneBench.GearVNum, Level = 1
            }, _result.OfType<RuSucPacket>().Single());
        }

        [TestMethod]
        public async Task EveryThirdLevelGivesARunePower()
        {
            _bench.WithGear(runes: new CarvedRune(RuneType.WeaponAttackIncreased, 2, true)).WithMaterials().Rolling(0, 0, 0);

            await SendAsync<RuneCarvingOperation>();

            CollectionAssert.AreEqual(new[]
            {
                new CarvedRune(RuneType.WeaponAttackIncreased, 2, false), new CarvedRune(RuneType.WeaponApocalypsePower, 1, true)
            }, _bench.Gear.Runes);
        }

        [TestMethod]
        public async Task AFullPieceOnlyRaisesTheRunesItHas()
        {
            CarvedRune[] passives =
            [
                new(RuneType.ArmorDefenceIncreased, 6, false), new(RuneType.ArmorHpIncreasedPercent, 2, true),
                new(RuneType.ArmorDodgeIncreased, 2, false)
            ];
            _bench.WithGear(EquipmentType.Armor, isHeroic: true, runes: passives).WithMaterials().Rolling(0, 0.99, 0);

            await SendAsync<RuneCarvingOperation>();

            Assert.AreEqual(new CarvedRune(RuneType.ArmorHpIncreasedPercent, 3, true), _bench.Gear.Runes.NotNull().Single(r => r.IsNewest));
            Assert.AreEqual(3, _bench.Gear.Runes.NotNull().Count);
        }

        [TestMethod]
        public async Task ABadFailureDamagesTheGear()
        {
            var rune = new CarvedRune(RuneType.WeaponAttackIncreased, 6, true);
            _bench.WithGear(runes: [rune, new(RuneType.WeaponHitRateIncreased, 6, false)]).WithMaterials()
                .Rolling((Rules.GetSuccessRate(12) + 0.1) / 100);

            await SendAsync<RuneCarvingOperation>();

            Assert.IsTrue(_bench.Gear.IsRuneDamaged);
            Assert.AreEqual(12, _bench.Gear.RuneLevel());
            Assert.AreEqual(Game18NConstString.RuneUpFailWeaponDamaged, Message().Message);
            Assert.AreEqual((byte)112, _result.OfType<IvnPacket>().Last().IvnSubPackets.NotNull().Single().NotNull().RuneLevel);
        }

        [TestMethod]
        [DataRow(0.6, false, Game18NConstString.RuneUpFailWeaponNoDamaged)]
        [DataRow(0.4, true, Game18NConstString.RuneUpFailButProtectedMaterials)]
        public async Task AScrollKeepsTheGearFromDamageAndMaySpareTheMaterials(double secondRoll, bool spared, Game18NConstString message)
        {
            _bench.WithGear(runes: new CarvedRune(RuneType.WeaponAttackIncreased, 6, true)).WithMaterials().Rolling(0.999, secondRoll);

            await SendAsync<FortuneRuneCarvingOperation>(UpgradePacketType.CarveRuneFortune);

            Assert.IsFalse(_bench.Gear.IsRuneDamaged);
            Assert.AreEqual((99, spared), (_bench.Count(MaterialType.FortuneRuneScroll), _bench.Count(MaterialType.LoaRunicPowder) == 100));
            PacketAssert.AreEqual(I18NPackets.Msgi(MessageType.Default, message, 2, 3000 + (int)MaterialType.FortuneRuneScroll), Message());
        }

        [TestMethod]
        public async Task AnEventScrollThatSavesTheMaterialsOfBoundGearIsNamed()
        {
            const short eventScroll = 9772;
            _bench.WithGear(runes: new CarvedRune(RuneType.WeaponAttackIncreased, 6, true)).WithMaterials().Rolling(0.999, 0.4);
            var scroll = _bench.Session.Character.Inventory.GetAll()
                .Single(i => i.ItemInstance.Item.Material == MaterialType.FortuneRuneScroll).ItemInstance;
            scroll.Item.VNum = eventScroll;
            scroll.ItemVNum = eventScroll;
            scroll.Item.OnlyForBoundItems = true;

            await SendAsync<FortuneRuneCarvingOperation>(UpgradePacketType.CarveRuneFortune);

            PacketAssert.AreEqual(I18NPackets.Msgi(MessageType.Default, Game18NConstString.RuneUpFailButProtectedMaterials, 2, (int)eventScroll), Message());
        }

        [TestMethod]
        public async Task ThePremiumScrollRaisesTheChanceAndHalvesTheGold()
        {
            _bench.WithGear(runes: new CarvedRune(RuneType.WeaponAttackIncreased, 6, true)).WithMaterials()
                .Rolling((Rules.GetSuccessRate(6) + 29) / 100, 0);

            await SendAsync<PremiumRuneCarvingOperation>(UpgradePacketType.CarveRunePremium);

            Assert.AreEqual(7, _bench.Gear.RuneLevel());
            Assert.AreEqual(100_000_000 - Rules.GetGoldCost(6) / 2, _bench.Session.Character.Gold);
        }

        [TestMethod]
        public async Task DamagedGearIsRefusedUntilItIsRepaired()
        {
            _bench.WithGear(runes: new CarvedRune(RuneType.WeaponAttackIncreased, 1, true)).WithMaterials().Rolling(0);
            _bench.Gear.IsRuneDamaged = true;

            await SendAsync<RuneCarvingOperation>();

            Assert.AreEqual(1, _bench.Gear.RuneLevel());
            Assert.AreEqual(Game18NConstString.WeaponIsDamaged, Message().Message);
        }

        [TestMethod]
        [DataRow(EquipmentType.MainWeapon, 79, false)]
        [DataRow(EquipmentType.SecondaryWeapon, 90, true)]
        [DataRow(EquipmentType.Armor, 90, false)]
        public async Task OtherGearCannotBeCarved(EquipmentType slot, int level, bool isHeroic)
        {
            _bench.WithGear(slot, (byte)level, isHeroic).WithMaterials().Rolling(0);

            await SendAsync<RuneCarvingOperation>();

            Assert.AreEqual((0, 0), (_bench.Gear.RuneLevel(), _result.Count));
        }

        [TestMethod]
        public async Task APartnersChampionWeaponIsRefused()
        {
            _bench.WithGear(isHeroic: true).WithMaterials().Rolling(0);
            _bench.Gear.Item.ItemSubType = 12;

            await SendAsync<RuneCarvingOperation>();

            Assert.AreEqual((Game18NConstString.CantBeUsed, 0), (Message().Message, _bench.Gear.RuneLevel()));
        }

        [TestMethod]
        public async Task SomeoneElsesGearIsRefused()
        {
            _bench.WithGear().WithMaterials().Rolling(0);
            _bench.Gear.BoundCharacterId = _bench.CharacterId + 1;

            await SendAsync<RuneCarvingOperation>();

            Assert.AreEqual(Game18NConstString.CannotCarveNotYourWeapon, Message().Message);
        }

        [TestMethod]
        public async Task TheHammerTakesEveryRuneAway()
        {
            _bench.WithGear(runes: new CarvedRune(RuneType.WeaponAttackIncreased, 4, true)).WithMaterials();
            _bench.Gear.IsRuneDamaged = true;

            await SendAsync<RuneCarvingOperation>(action: RuneAction.Remove);

            Assert.AreEqual((0, false, 99), (_bench.Gear.RuneLevel(), _bench.Gear.IsRuneDamaged, _bench.Count(MaterialType.RuneRemovalHammer)));
            Assert.AreEqual(Game18NConstString.RuneRemoved, Message().Message);
        }

        private MsgiPacket Message() => _result.OfType<MsgiPacket>().Single();

        private async Task SendAsync<T>(UpgradePacketType kind = UpgradePacketType.CarveRune, RuneAction action = RuneAction.Carve) where T : class, IUpgradeOperation =>
            _result = await _bench.World.Create<T>().ExecuteAsync(_bench.Session, new UpgradePacket
            {
                UpgradeType = kind, RuneAction = action, InventoryType = PocketType.Equipment, Slot = RuneBench.GearSlot
            });
    }
}
