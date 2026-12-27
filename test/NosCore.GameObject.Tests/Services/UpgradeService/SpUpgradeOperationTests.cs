//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.SpUpgradeService;
using NosCore.Data.Enumerations;
using FamilyLogType = NosCore.Data.Enumerations.Family.FamilyLogType;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FamilyService;

namespace NosCore.GameObject.Tests.Services.UpgradeService
{
    [TestClass]
    public class SpUpgradeOperationTests
    {
        private TestWorld World;
        private ClientSession _session;
        private Mock<IRandomProvider> _random;
        private Mock<IUpgradeAnnouncementService> _announcements;
        private Mock<IFamilyLogService> _familyLog;
        private SpUpgradeOperation _unprotected;
        private SpUpgradeProtectedOperation _protected;
        private SpecialistInstance _card;
        private IReadOnlyList<IPacket> _result = Array.Empty<IPacket>();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _random = new Mock<IRandomProvider>();
            _announcements = new Mock<IUpgradeAnnouncementService>();
            _familyLog = new Mock<IFamilyLogService>();
            _unprotected = new SpUpgradeOperation(World.InventoryService, _random.Object, World.ActionLog.Object,
                new SpUpgradeService(), UpgradeMaterials.Catalog(), _announcements.Object, _familyLog.Object);
            _protected = new SpUpgradeProtectedOperation(World.InventoryService, _random.Object, World.ActionLog.Object,
                new SpUpgradeService(), UpgradeMaterials.Catalog(), _announcements.Object, _familyLog.Object);
            _session.Character.Gold = 10_000_000;
        }

        [TestMethod]
        public async Task ASuccessAddsALevelAndSpendsTheSouls()
        {
            PlaceCard(upgrade: 0, spLevel: 30);
            AddMaterials();
            Roll(0.99);

            await UpgradeAsync(_unprotected);

            Assert.AreEqual((byte)1, _card.Upgrade);
            Assert.AreEqual(100 - 3, Count(UpgradeMaterials.VNum(MaterialType.AngelsFeather)));
            Assert.AreEqual(100 - 1, Count(UpgradeMaterials.VNum(MaterialType.FullMoonCrystal)));
            Assert.AreEqual(100 - 2, Count(UpgradeMaterials.VNum(MaterialType.GreenSoul)));
            Assert.AreEqual(10_000_000 - 200_000, _session.Character.Gold);
            Assert.AreEqual(Game18NConstString.UpgradeSuccessful, Msgi().Message);
        }

        [TestMethod]
        public async Task AHeroSoulCardSpendsOrcSoulstonesInsteadOfGreenSouls()
        {
            PlaceCard(upgrade: 0, spLevel: 30, SpecialistUpgradeMaterial.HeroSouls);
            AddMaterials();
            Roll(0.99);

            await UpgradeAsync(_unprotected);

            Assert.AreEqual((byte)1, _card.Upgrade);
            Assert.AreEqual(100 - 2, Count(UpgradeMaterials.VNum(MaterialType.OrcSoulstone)));
            Assert.AreEqual(100, Count(UpgradeMaterials.VNum(MaterialType.GreenSoul)));
        }

        [TestMethod]
        public async Task AFailureKeepsTheLevelAndTheSouls()
        {
            PlaceCard(upgrade: 0, spLevel: 30);
            AddMaterials();
            Roll(0.10);

            await UpgradeAsync(_unprotected);

            Assert.AreEqual((byte)0, _card.Upgrade);
            Assert.AreEqual((sbyte)0, _card.Rare);
            Assert.AreEqual(100 - 3, Count(UpgradeMaterials.VNum(MaterialType.AngelsFeather)));
            Assert.AreEqual(100, Count(UpgradeMaterials.VNum(MaterialType.GreenSoul)));
            Assert.AreEqual(Game18NConstString.SpecialistUpgradeFailed, Msgi().Message);
        }

        [TestMethod]
        public async Task ARollUnderTheDestructionRateDestroysTheSoul()
        {
            PlaceCard(upgrade: 5, spLevel: 50);
            AddMaterials();
            Roll(0.10);

            await UpgradeAsync(_unprotected);

            Assert.AreEqual((byte)5, _card.Upgrade);
            Assert.AreEqual(SpUpgradeOperationBase.DestroyedSoulRare, _card.Rare);
            Assert.AreEqual(Game18NConstString.SpecialistSouldDestroyed, Msgi().Message);
        }

        [TestMethod]
        public async Task AProtectionScrollSavesTheSoul()
        {
            PlaceCard(upgrade: 5, spLevel: 50);
            AddMaterials();
            Roll(0.10);

            await UpgradeAsync(_protected);

            Assert.AreEqual((sbyte)0, _card.Rare);
            Assert.AreEqual(100 - 1, Count(UpgradeMaterials.VNum(MaterialType.LowerSpProtectionScroll)));
            Assert.AreEqual(Game18NConstString.SpecialistSouldProtected, Msgi().Message);
        }

        [TestMethod]
        [DataRow(true, 0.10, 100, true)]
        [DataRow(false, 0.10, 100, false)]
        [DataRow(true, 0.99, 100, false)]
        [DataRow(true, 0.10, 1, false)]
        public async Task MaxUpgradeGoesOnAfterAFailureThatCanBePaidAgain(bool repeats, double roll, int scrolls, bool goesOn)
        {
            PlaceCard(upgrade: 5, spLevel: 50);
            AddMaterials();
            _session.Character.Inventory.GetAll().Single(i => i.ItemInstance.ItemVNum == UpgradeMaterials.VNum(MaterialType.LowerSpProtectionScroll))
                .ItemInstance.Amount = (short)scrolls;
            Roll(roll);

            await UpgradeAsync(_protected, repeats);

            Assert.AreEqual(goesOn, _result.OfType<ShopContPacket>().Any(p => p.Type == ShopContType.SpecialistUpgrade));
            Assert.AreEqual(!goesOn, _result.OfType<ShopEndPacket>().Any());
        }

        [TestMethod]
        public async Task EventCopiesOfTheScrollAndFullMoonCrystalArePaidWith()
        {
            PlaceCard(upgrade: 0, spLevel: 30);
            Hold(UpgradeMaterials.VNum(MaterialType.AngelsFeather), 0);
            Hold(UpgradeMaterials.VNum(MaterialType.GreenSoul), 1);
            Hold(EventLowerScroll, 2, MaterialType.LowerSpProtectionScroll);
            Hold(EventFullMoonCrystal, 3, MaterialType.FullMoonCrystal);
            Roll(0.99);

            await UpgradeAsync(_protected);

            Assert.AreEqual((byte)1, _card.Upgrade);
            Assert.AreEqual(100 - 1, Count(EventLowerScroll));
            Assert.AreEqual(100 - 1, Count(EventFullMoonCrystal));
        }

        [TestMethod]
        [DataRow((byte)9, MaterialType.LowerSpProtectionScroll)]
        [DataRow((byte)14, MaterialType.HigherSpProtectionScroll)]
        [DataRow((byte)15, MaterialType.DragonCardProtectionScroll)]
        [DataRow((byte)17, MaterialType.DragonCardProtectionScroll)]
        public async Task EachScrollProtectsItsOwnLevels(byte upgrade, MaterialType scroll)
        {
            PlaceCard(upgrade: upgrade, spLevel: 99);
            _session.Character.Gold = 10_000_000;
            foreach (var (material, slot) in new[] { MaterialType.AngelsFeather, MaterialType.FullMoonCrystal, MaterialType.RedSoul,
                         MaterialType.BlueSoul, MaterialType.DragonGem, scroll }.Select((s, i) => (s, (short)i)))
            {
                Hold(UpgradeMaterials.VNum(material), slot, material);
            }

            Roll(0.0);

            await UpgradeAsync(_protected);

            Assert.AreEqual((sbyte)0, _card.Rare);
            Assert.AreEqual(100 - 1, Count(UpgradeMaterials.VNum(scroll)));
            Assert.AreEqual(Game18NConstString.SpecialistSouldProtected, Msgi().Message);
        }

        [TestMethod]
        [DataRow(true, 100 - 10, 100 - 6, 10_000_000 - 250_000)]
        [DataRow(false, 100 - 20, 100 - 12, 10_000_000 - 500_000)]
        public async Task APremiumScrollHalvesTheOtherCostsOfTheWindowItOpens(bool opened, int feathers, int moons, int gold)
        {
            PlaceCard(upgrade: 5, spLevel: 50);
            AddMaterials();
            ThePremiumScrollOpensTheWindow();
            if (!opened)
            {
                _session.Character.NpcDialog = null;
            }

            Roll(0.10);

            await UpgradeAsync(_protected);

            Assert.AreEqual(Game18NConstString.SpecialistSouldProtected, Msgi().Message);
            Assert.AreEqual(feathers, Count(UpgradeMaterials.VNum(MaterialType.AngelsFeather)));
            Assert.AreEqual(moons, Count(UpgradeMaterials.VNum(MaterialType.FullMoonCrystal)));
            Assert.AreEqual(gold, _session.Character.Gold);
            Assert.AreEqual(opened ? 99 : 100, Count(PremiumScroll));
            Assert.AreEqual(opened ? 100 : 99, Count(UpgradeMaterials.VNum(MaterialType.LowerSpProtectionScroll)));
        }

        [TestMethod]
        [DataRow(10, 6, true)]
        [DataRow(9, 6, false)]
        [DataRow(10, 5, false)]
        public async Task HalfTheMaterialsAreEnoughUnderAPremiumScroll(int feathers, int moons, bool upgrades)
        {
            PlaceCard(upgrade: 5, spLevel: 50);
            Hold(UpgradeMaterials.VNum(MaterialType.AngelsFeather), 0, amount: (short)feathers);
            Hold(UpgradeMaterials.VNum(MaterialType.FullMoonCrystal), 1, amount: (short)moons);
            Hold(UpgradeMaterials.VNum(MaterialType.RedSoul), 2);
            ThePremiumScrollOpensTheWindow();
            Roll(0.99);

            await UpgradeAsync(_protected);

            Assert.AreEqual(upgrades ? 6 : 5, _card.Upgrade);
        }

        [TestMethod]
        public async Task FromPlusTenTheRedScrollAndBlueSoulsAreUsed()
        {
            PlaceCard(upgrade: 10, spLevel: 60);
            AddMaterials();
            Roll(0.99);

            await UpgradeAsync(_protected);

            Assert.AreEqual((byte)11, _card.Upgrade);
            Assert.AreEqual(100 - 1, Count(UpgradeMaterials.VNum(MaterialType.HigherSpProtectionScroll)));
            Assert.AreEqual(100, Count(UpgradeMaterials.VNum(MaterialType.LowerSpProtectionScroll)));
            Assert.AreEqual(100 - 1, Count(UpgradeMaterials.VNum(MaterialType.BlueSoul)));
        }

        [TestMethod]
        [DataRow((byte)4, (byte)20, Game18NConstString.SpecialistCardRequireLevelTwentyOne)]
        [DataRow((byte)5, (byte)40, Game18NConstString.SpecialistCardRequireLevelFourtyOne)]
        [DataRow((byte)14, (byte)50, Game18NConstString.SpecialistCardRequireLevelFiftyOne)]
        [DataRow((byte)15, (byte)60, Game18NConstString.SpFurtherJobLevelSixtyOne)]
        public async Task ACardBelowTheJobLevelIsRefused(byte upgrade, byte jobLevel, Game18NConstString line)
        {
            PlaceCard(upgrade: upgrade, spLevel: jobLevel);
            AddMaterials();

            await UpgradeAsync(_unprotected);

            Assert.AreEqual(line, Sayi().Message);
            Assert.AreEqual(100, Count(UpgradeMaterials.VNum(MaterialType.AngelsFeather)));
        }

        [TestMethod]
        public async Task MissingFeathersAreNamed()
        {
            PlaceCard(upgrade: 0, spLevel: 30);

            await UpgradeAsync(_unprotected);

            Assert.AreEqual(Game18NConstString.NotEnoughAngelFeathers, Sayi().Message);
        }

        [TestMethod]
        [DataRow((byte)0, SpecialistUpgradeMaterial.Souls, MaterialType.GreenSoul, Game18NConstString.NotEnoughGreenSouls)]
        [DataRow((byte)5, SpecialistUpgradeMaterial.Souls, MaterialType.RedSoul, Game18NConstString.NotEnoughRedSouls)]
        [DataRow((byte)10, SpecialistUpgradeMaterial.Souls, MaterialType.BlueSoul, Game18NConstString.NotEnoughBlueSouls)]
        [DataRow((byte)0, SpecialistUpgradeMaterial.DragonParts, MaterialType.DragonSkin, Game18NConstString.NotEnoughIngredients)]
        [DataRow((byte)5, SpecialistUpgradeMaterial.DragonParts, MaterialType.DragonBlood, Game18NConstString.NotEnoughIngredients)]
        [DataRow((byte)10, SpecialistUpgradeMaterial.DragonParts, MaterialType.DragonHeart, Game18NConstString.NotEnoughIngredients)]
        [DataRow((byte)5, SpecialistUpgradeMaterial.HeroSouls, MaterialType.AncientHerosSoul, Game18NConstString.NotEnoughIngredients)]
        [DataRow((byte)10, SpecialistUpgradeMaterial.HeroSouls, MaterialType.GleamingAncientHerosSoul, Game18NConstString.NotEnoughIngredients)]
        public async Task EachCardAsksForItsOwnSouls(byte upgrade, SpecialistUpgradeMaterial kind, MaterialType soul, Game18NConstString line)
        {
            PlaceCard(upgrade: upgrade, spLevel: 99, kind);
            Hold(UpgradeMaterials.VNum(MaterialType.AngelsFeather), 0);
            Hold(UpgradeMaterials.VNum(MaterialType.FullMoonCrystal), 1);
            Roll(0.999);

            await UpgradeAsync(_unprotected);
            Assert.AreEqual(line, Sayi().Message);
            Assert.AreEqual(upgrade, _card.Upgrade);

            Hold(UpgradeMaterials.VNum(soul), 2);
            await UpgradeAsync(_unprotected);

            Assert.AreEqual(upgrade + 1, _card.Upgrade);
            Assert.IsTrue(Count(UpgradeMaterials.VNum(soul)) < 100);
        }

        [TestMethod]
        public async Task ADestroyedCardIsRefused()
        {
            PlaceCard(upgrade: 3, spLevel: 30);
            _card.Rare = SpUpgradeOperationBase.DestroyedSoulRare;
            AddMaterials();

            await UpgradeAsync(_unprotected);

            Assert.AreEqual(Game18NConstString.CantUseBecauseSoulDestroyed, Sayi().Message);
        }

        [TestMethod]
        public async Task APlusTwentyCardIsRefused()
        {
            PlaceCard(upgrade: 20, spLevel: 99);
            AddMaterials();

            await UpgradeAsync(_unprotected);

            Assert.AreEqual(Game18NConstString.MaximumUpgradeReached, Sayi().Message);
        }

        [TestMethod]
        public async Task FromPlusFifteenACardSpendsDragonGemsInsteadOfSouls()
        {
            PlaceCard(upgrade: 15, spLevel: 99);
            AddMaterials();
            Roll(0.999);

            await UpgradeAsync(_unprotected);

            Assert.AreEqual((byte)16, _card.Upgrade);
            Assert.AreEqual(100 - 2, Count(UpgradeMaterials.VNum(MaterialType.DragonGem)));
            Assert.AreEqual(100, Count(UpgradeMaterials.VNum(MaterialType.BlueSoul)));
            Assert.AreEqual(100, Count(UpgradeMaterials.VNum(MaterialType.DimensiolithShard)));
        }

        [TestMethod]
        public async Task FromPlusFifteenACardOfAnotherDimensionAlsoSpendsShards()
        {
            PlaceCard(upgrade: 15, spLevel: 99, SpecialistUpgradeMaterial.HeroSoulsAndShards);
            AddMaterials();
            Roll(0.999);

            await UpgradeAsync(_unprotected);

            Assert.AreEqual((byte)16, _card.Upgrade);
            Assert.AreEqual(100 - 2, Count(UpgradeMaterials.VNum(MaterialType.DragonGem)));
            Assert.AreEqual(100 - 1, Count(UpgradeMaterials.VNum(MaterialType.DimensiolithShard)));
        }

        [TestMethod]
        public async Task ACardReachingFifteenIsAnnouncedToEveryone()
        {
            PlaceCard(upgrade: 14, spLevel: 99);
            AddMaterials();
            Roll(0.99);

            await UpgradeAsync(_unprotected);

            Assert.AreEqual((byte)15, _card.Upgrade);
            _announcements.Verify(a => a.AnnounceAsync(_session, _card, 15), Times.Once);
        }

        [TestMethod]
        public async Task ACardBelowFifteenIsNotAnnounced()
        {
            PlaceCard(upgrade: 13, spLevel: 99);
            AddMaterials();
            Roll(0.99);

            await UpgradeAsync(_unprotected);

            Assert.AreEqual((byte)14, _card.Upgrade);
            _announcements.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task ACardReachingNineIsRecordedInTheFamilyHistory()
        {
            _session.Character.Family = new Family { FamilyId = 7, Name = "Upgraders" };
            PlaceCard(upgrade: 8, spLevel: 60);
            AddMaterials();
            Roll(0.999);

            await UpgradeAsync(_unprotected);

            Assert.AreEqual((byte)9, _card.Upgrade);
            var expected = new object[] { _session.Character.Name, _card.ItemVNum, (byte)9 };
            _familyLog.Verify(l => l.AddAsync(7, FamilyLogType.ItemUpgraded,
                It.Is<object[]>(a => Enumerable.SequenceEqual(a, expected))), Times.Once);
        }

        [TestMethod]
        public async Task ACardBelowNineIsNotRecordedInTheFamilyHistory()
        {
            _session.Character.Family = new Family { FamilyId = 7, Name = "Upgraders" };
            PlaceCard(upgrade: 7, spLevel: 60);
            AddMaterials();
            Roll(0.999);

            await UpgradeAsync(_unprotected);

            Assert.AreEqual((byte)8, _card.Upgrade);
            _familyLog.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task AFailedUpgradeIsNotAnnounced()
        {
            PlaceCard(upgrade: 14, spLevel: 99);
            AddMaterials();
            Roll(0.5);

            await UpgradeAsync(_protected);

            Assert.AreEqual((byte)14, _card.Upgrade);
            _announcements.VerifyNoOtherCalls();
        }

        private void PlaceCard(byte upgrade, byte spLevel, SpecialistUpgradeMaterial materials = SpecialistUpgradeMaterial.Souls)
        {
            _card = new SpecialistInstance(new Item
            {
                VNum = 901, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist,
                EquipmentSlot = EquipmentType.Sp, SpecialistUpgradeMaterial = materials,
            })
            {
                Amount = 1,
                Upgrade = upgrade,
                SpLevel = spLevel,
            };
            _session.Character.Hold(_card, NoscorePocketType.Equipment, 0);
        }

        private void AddMaterials()
        {
            short slot = 0;
            foreach (var vnum in new[]
                     {
                         UpgradeMaterials.VNum(MaterialType.AngelsFeather), UpgradeMaterials.VNum(MaterialType.FullMoonCrystal),
                         UpgradeMaterials.VNum(MaterialType.GreenSoul), UpgradeMaterials.VNum(MaterialType.RedSoul),
                         UpgradeMaterials.VNum(MaterialType.BlueSoul), UpgradeMaterials.VNum(MaterialType.LowerSpProtectionScroll),
                         UpgradeMaterials.VNum(MaterialType.HigherSpProtectionScroll), UpgradeMaterials.VNum(MaterialType.DragonGem),
                         UpgradeMaterials.VNum(MaterialType.DimensiolithShard), UpgradeMaterials.VNum(MaterialType.OrcSoulstone),
                     })
            {
                _session.Character.Hold(new ItemInstance(new Item { VNum = vnum, Type = NoscorePocketType.Main }) { Amount = 100 },
                    NoscorePocketType.Main, slot++);
            }
        }

        private const short EventLowerScroll = 9463;
        private const short PremiumScroll = 9497;
        private const short EventFullMoonCrystal = 9131;

        private void ThePremiumScrollOpensTheWindow()
        {
            Hold(PremiumScroll, 30, MaterialType.PremiumLowerSpProtectionScroll);
            _session.Character.NpcDialog = new NpcDialog(NpcDialogWindow.Upgrade, null, 0, Guid.Empty, OpenedBy: new ItemDto
            {
                VNum = PremiumScroll, Material = MaterialType.PremiumLowerSpProtectionScroll
            });
        }

        private void Hold(short vnum, short slot, MaterialType material = MaterialType.None, short amount = 100) =>
            _session.Character.Hold(new ItemInstance(new Item { VNum = vnum, Type = NoscorePocketType.Main, Material = material }) { Amount = amount },
                NoscorePocketType.Main, slot);

        private void Roll(double value) => _random.Setup(r => r.NextDouble()).Returns(value);

        private async Task UpgradeAsync(IUpgradeOperation operation, bool repeats = false) =>
            _result = await operation.ExecuteAsync(_session, new UpgradePacket
            {
                UpgradeType = operation.Kind,
                InventoryType = PocketType.Equipment,
                Slot = 0,
                RepeatUntilSuccess = repeats,
            });

        private int Count(short vnum) => _session.Character.Inventory.CountItem(vnum);

        private MsgiPacket Msgi() => _result.OfType<MsgiPacket>().Single();

        private SayiPacket Sayi() => _result.OfType<SayiPacket>().Single();
    }
}
