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
using NosCore.Algorithm.SpPerfectionService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Tests.Services.UpgradeService
{
    [TestClass]
    public class SpPerfectionOperationTests
    {
        private TestWorld World;
        private ClientSession _session;
        private Mock<IRandomProvider> _random;
        private SpPerfectionOperationBase _operation;
        private SpecialistInstance _card;
        private IReadOnlyList<IPacket> _result = Array.Empty<IPacket>();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _random = new Mock<IRandomProvider>();
            _operation = new SpPerfectionOperation(World.InventoryService, _random.Object, World.ActionLog.Object,
                new SpPerfectionService(), UpgradeMaterials.Catalog());
            _session.Character.Gold = 10_000_000;
        }

        [TestMethod]
        public async Task ASuccessRaisesThePerfectionAndTheRolledStat()
        {
            PlaceCard(MaterialType.SmallRubyOfCompletion, perfection: 0);
            AddStones(UpgradeMaterials.VNum(MaterialType.SmallRubyOfCompletion));
            Roll(0.0);

            await PerfectAsync();

            Assert.AreEqual((byte)1, _card.SpStoneUpgrade);
            Assert.AreEqual((byte)1, _card.SpDamage);
            Assert.AreEqual(100 - 1, Count(UpgradeMaterials.VNum(MaterialType.SmallRubyOfCompletion)));
            Assert.AreEqual(10_000_000 - 5_000, _session.Character.Gold);
            var msgi = Msgi();
            Assert.AreEqual(Game18NConstString.PerfectingSpecialistSuccessful, msgi.Message);
            Assert.AreEqual((long)Game18NConstString.Attack, msgi.Game18NArguments[0]);
            Assert.AreEqual(1L, msgi.Game18NArguments[1]);
            Assert.IsFalse(_result.OfType<SayiPacket>().Any());
        }

        [TestMethod]
        public async Task AFailureSpendsTheStonesAndKeepsTheCard()
        {
            PlaceCard(MaterialType.SmallRubyOfCompletion, perfection: 0);
            AddStones(UpgradeMaterials.VNum(MaterialType.SmallRubyOfCompletion));
            Roll(0.6);

            await PerfectAsync();

            Assert.AreEqual((byte)0, _card.SpStoneUpgrade);
            Assert.AreEqual((byte)0, _card.SpDamage);
            Assert.AreEqual(100 - 1, Count(UpgradeMaterials.VNum(MaterialType.SmallRubyOfCompletion)));
            Assert.AreEqual(10_000_000 - 5_000, _session.Character.Gold);
            Assert.AreEqual(Game18NConstString.PerfectingSpecialistFailed, Msgi().Message);
        }

        [TestMethod]
        [DataRow(0, Game18NConstString.Attack, nameof(SpecialistInstance.SpDamage))]
        [DataRow(2, Game18NConstString.Attack, nameof(SpecialistInstance.SpDamage))]
        [DataRow(3, Game18NConstString.Defence, nameof(SpecialistInstance.SpDefence))]
        [DataRow(5, Game18NConstString.Defence, nameof(SpecialistInstance.SpDefence))]
        [DataRow(6, Game18NConstString.Element, nameof(SpecialistInstance.SpElement))]
        [DataRow(8, Game18NConstString.Element, nameof(SpecialistInstance.SpElement))]
        [DataRow(9, Game18NConstString.HpMp, nameof(SpecialistInstance.SpHp))]
        [DataRow(11, Game18NConstString.HpMp, nameof(SpecialistInstance.SpHp))]
        [DataRow(12, Game18NConstString.FireResistance, nameof(SpecialistInstance.SpFire))]
        [DataRow(13, Game18NConstString.WaterResistance, nameof(SpecialistInstance.SpWater))]
        [DataRow(14, Game18NConstString.LightResistance, nameof(SpecialistInstance.SpLight))]
        [DataRow(15, Game18NConstString.ShadowResistance, nameof(SpecialistInstance.SpDark))]
        public async Task EachFaceOfTheStatRollRaisesItsOwnStat(int face, Game18NConstString stat, string property)
        {
            PlaceCard(MaterialType.SmallRubyOfCompletion, perfection: 0);
            AddStones(UpgradeMaterials.VNum(MaterialType.SmallRubyOfCompletion));
            _random.SetupSequence(r => r.NextDouble()).Returns(0.0).Returns(0.0).Returns((face + 0.5) / 16);

            await PerfectAsync();

            Assert.AreEqual((byte)1, typeof(SpecialistInstance).GetProperty(property)?.GetValue(_card));
            Assert.AreEqual((long)stat, Msgi().Game18NArguments[0]);
            var others = new[]
            {
                _card.SpDamage, _card.SpDefence, _card.SpElement, _card.SpHp, _card.SpFire, _card.SpWater, _card.SpLight, _card.SpDark,
            };
            Assert.AreEqual(1, others.Sum(v => (int)v), "only the rolled stat moves");
        }

        [TestMethod]
        public async Task FromEightyASuccessCanGiveFivePoints()
        {
            PlaceCard(MaterialType.SmallObsidianOfCompletion, perfection: 80);
            AddStones(UpgradeMaterials.VNum(MaterialType.SmallObsidianOfCompletion));
            _random.SetupSequence(r => r.NextDouble()).Returns(0.0).Returns(0.9).Returns(0.0);

            await PerfectAsync();

            Assert.AreEqual((byte)5, _card.SpDamage);
        }

        [TestMethod]
        public async Task TheLastFaceOfTheRollIsShadowResistance()
        {
            PlaceCard(MaterialType.SmallObsidianOfCompletion, perfection: 0);
            AddStones(UpgradeMaterials.VNum(MaterialType.SmallObsidianOfCompletion));
            _random.SetupSequence(r => r.NextDouble()).Returns(0.0).Returns(0.0).Returns(0.99);

            await PerfectAsync();

            Assert.AreEqual((byte)1, _card.SpDark);
            Assert.AreEqual(100 - 1, Count(UpgradeMaterials.VNum(MaterialType.SmallObsidianOfCompletion)));
        }

        [TestMethod]
        public async Task FromPerfectionTwentyTwoStonesAndMoreGoldAreUsed()
        {
            PlaceCard(MaterialType.SmallSapphireOfCompletion, perfection: 20);
            AddStones(UpgradeMaterials.VNum(MaterialType.SmallSapphireOfCompletion));
            Roll(0.99);

            await PerfectAsync();

            Assert.AreEqual(100 - 2, Count(UpgradeMaterials.VNum(MaterialType.SmallSapphireOfCompletion)));
            Assert.AreEqual(10_000_000 - 10_000, _session.Character.Gold);
        }

        [TestMethod]
        public async Task TheCardsOwnStoneIsRequired()
        {
            PlaceCard(MaterialType.SmallRubyOfCompletion, perfection: 0);
            AddStones(UpgradeMaterials.VNum(MaterialType.SmallSapphireOfCompletion));

            await PerfectAsync();

            Assert.AreEqual(Game18NConstString.NotEnoughIngredients, _result.OfType<InfoiPacket>().Single().Message);
            Assert.AreEqual((byte)0, _card.SpStoneUpgrade);
            Assert.AreEqual(10_000_000, _session.Character.Gold);
        }

        [TestMethod]
        public async Task ACardWithoutAStoneCannotBePerfected()
        {
            PlaceCard(MaterialType.None, perfection: 0);
            AddStones(UpgradeMaterials.VNum(MaterialType.SmallRubyOfCompletion));

            await PerfectAsync();

            Assert.IsFalse(_result.Any());
            Assert.AreEqual(100, Count(UpgradeMaterials.VNum(MaterialType.SmallRubyOfCompletion)));
        }

        [TestMethod]
        public async Task ADestroyedCardIsRefused()
        {
            PlaceCard(MaterialType.SmallRubyOfCompletion, perfection: 0);
            _card.Rare = SpUpgradeOperationBase.DestroyedSoulRare;
            AddStones(UpgradeMaterials.VNum(MaterialType.SmallRubyOfCompletion));

            await PerfectAsync();

            Assert.AreEqual(Game18NConstString.CantUseBecauseSoulDestroyed, Sayi().Message);
            Assert.AreEqual(100, Count(UpgradeMaterials.VNum(MaterialType.SmallRubyOfCompletion)));
        }

        [TestMethod]
        public async Task AFullyPerfectedCardIsRefused()
        {
            PlaceCard(MaterialType.SmallRubyOfCompletion, perfection: 100);
            AddStones(UpgradeMaterials.VNum(MaterialType.SmallRubyOfCompletion));

            await PerfectAsync();

            Assert.AreEqual(Game18NConstString.MaximumUpgradeReached, Sayi().Message);
        }

        [TestMethod]
        [DataRow(MaterialType.LowerDivinePerfectionScroll, (byte)60)]
        [DataRow(MaterialType.LowerDivinePerfectionScroll, (byte)79)]
        [DataRow(MaterialType.HigherDivinePerfectionScroll, (byte)80)]
        [DataRow(MaterialType.HigherDivinePerfectionScroll, (byte)99)]
        public async Task ADivineScrollMakesThePerfectionCertain(MaterialType scroll, byte perfection)
        {
            UseDivineScroll(scroll);
            PlaceCard(MaterialType.RubyOfCompletion, perfection);
            AddStones(UpgradeMaterials.VNum(MaterialType.RubyOfCompletion));
            Roll(0.9999);

            await PerfectAsync();

            Assert.AreEqual((byte)(perfection + 1), _card.SpStoneUpgrade);
            Assert.AreEqual(0, Count(UpgradeMaterials.VNum(scroll)));
        }

        [TestMethod]
        [DataRow(MaterialType.LowerDivinePerfectionScroll, (byte)59, Game18NConstString.ImprovesSpecialistPerfectionSixtyToSeventyNine)]
        [DataRow(MaterialType.LowerDivinePerfectionScroll, (byte)80, Game18NConstString.ImprovesSpecialistPerfectionSixtyToSeventyNine)]
        [DataRow(MaterialType.HigherDivinePerfectionScroll, (byte)79, Game18NConstString.ImprovesSpecialistPerfectionEightyToNinetyNine)]
        public async Task ADivineScrollIsRefusedOutsideItsLevels(MaterialType scroll, byte perfection, Game18NConstString refusal)
        {
            UseDivineScroll(scroll);
            PlaceCard(MaterialType.RubyOfCompletion, perfection);
            AddStones(UpgradeMaterials.VNum(MaterialType.RubyOfCompletion));

            await PerfectAsync();

            Assert.AreEqual(refusal, Sayi().Message);
            Assert.AreEqual(perfection, _card.SpStoneUpgrade);
            Assert.AreEqual(1, Count(UpgradeMaterials.VNum(scroll)));
        }

        private void UseDivineScroll(MaterialType material)
        {
            var scroll = new Item { VNum = UpgradeMaterials.VNum(material), Type = NoscorePocketType.Main, Material = material };
            _session.Character.Hold(new ItemInstance(scroll) { Amount = 1 }, NoscorePocketType.Main, 0);
            World.NpcDialogService.OpenRemotely(_session.Character, NpcDialogWindow.ShopMenu, 129, scroll);
            _operation = new DivineSpPerfectionOperation(World.InventoryService, _random.Object, World.ActionLog.Object,
                new SpPerfectionService(), UpgradeMaterials.Catalog());
        }

        private void PlaceCard(MaterialType stone, byte perfection)
        {
            _card = new SpecialistInstance(new Item
            {
                VNum = 901, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist,
                EquipmentSlot = EquipmentType.Sp, PerfectionMaterial = stone,
            })
            {
                Amount = 1,
                SpLevel = 50,
                SpStoneUpgrade = perfection,
            };
            _session.Character.Hold(_card, NoscorePocketType.Equipment, 0);
        }

        private void AddStones(short vnum)
        {
            _session.Character.Hold(new ItemInstance(new Item { VNum = vnum, Type = NoscorePocketType.Etc }) { Amount = 100 },
                NoscorePocketType.Etc, 0);
        }

        private void Roll(double value) => _random.Setup(r => r.NextDouble()).Returns(value);

        private async Task PerfectAsync() =>
            _result = await _operation.ExecuteAsync(_session, new UpgradePacket
            {
                UpgradeType = _operation.Kind,
                InventoryType = PocketType.Equipment,
                Slot = 0,
            });

        private int Count(short vnum) => _session.Character.Inventory.CountItem(vnum);

        private MsgiPacket Msgi() => _result.OfType<MsgiPacket>().Single();

        private SayiPacket Sayi() => _result.OfType<SayiPacket>().Single();
    }
}
