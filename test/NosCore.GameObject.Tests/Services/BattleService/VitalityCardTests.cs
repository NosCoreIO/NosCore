//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.RarityPointService;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.HpService;
using NosCore.Algorithm.MpService;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class VitalityCardTests
    {
        private const short HatVnum = 920;

        private static readonly List<ItemDto> Catalog = new()
        {
            new Item
            {
                VNum = HatVnum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Fashion,
                EquipmentSlot = EquipmentType.Hat
            },
        };

        private TestWorld World;
        private ClientSession _session;
        private int _bareHp;
        private int _bareMp;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            Service().Refresh(_session.Character);
            _bareHp = _session.Character.MaxHp;
            _bareMp = _session.Character.MaxMp;
        }

        private VitalityService Service(params BCardDto[] hatEffects)
        {
            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(new List<BuffInstance>());
            return new VitalityService(new HpService(), new MpService(),
                new EquipmentStatsService(new CardCatalog(new List<CardDto>(), hatEffects.ToList(), new List<ItemDto>()),
                    new Mock<IDao<EquipmentOptionDto, Guid>>().Object,
                    new NosCore.GameObject.Services.SpecialistCardService.SpecialistCardService(
                        new NosCore.Algorithm.SpecialistPointService.SpecialistPointService()),
                    new NosCore.Algorithm.SpPerfectionService.SpPerfectionService()),
                buffs.Object, new NosCore.GameObject.Services.SkillService.PassiveSkillService(new NpcCombatCatalog([], [], [], [])));
        }

        private static BCardDto Card(BCardEffect effect, int first, int second = 0, bool levelScaled = false, bool levelDivided = false) => new()
        {
            ItemVNum = HatVnum,
            Type = effect.Type(),
            SubType = effect.SubType(),
            FirstData = first,
            SecondData = second,
            IsLevelScaled = levelScaled,
            IsLevelDivided = levelDivided
        };

        private void WearHatWith(params BCardDto[] effects)
        {
            var items = new ItemGenerationService(new ItemCatalog(Catalog), NullLoggerFactory.Instance,
                World.LogLanguageLocalizer, new RarityPointService(), new NosCore.GameObject.Services.BattleService.RandomProvider());
            _session.Character.InventoryService.AddItemToPocket(
                InventoryItemInstance.Create(items.Create(HatVnum, 1), _session.Character.CharacterId),
                NoscorePocketType.Wear, (short)EquipmentType.Hat);
            Service(effects).Refresh(_session.Character);
        }

        [TestMethod]
        [DataRow(BCardEffect.MaxHpmpMaximumHpIncreased, 30, 0)]
        [DataRow(BCardEffect.MaxHpmpMaximumHpDecreased, -30, 0)]
        [DataRow(BCardEffect.MaxHpmpMaximumMpIncreased, 0, 30)]
        [DataRow(BCardEffect.MaxHpmpMaximumMpDecreased, 0, -30)]
        [DataRow(BCardEffect.MaxHpmpMaximumHpmpIncreased, 30, 30)]
        [DataRow(BCardEffect.MaxHpmpMaximumHpmpDecreased, -30, -30)]
        public void AFlatCardMovesTheMaximaByItsValue(BCardEffect effect, int hpDelta, int mpDelta)
        {
            WearHatWith(Card(effect, 30));

            Assert.AreEqual(_bareHp + hpDelta, _session.Character.MaxHp);
            Assert.AreEqual(_bareMp + mpDelta, _session.Character.MaxMp);
        }

        [TestMethod]
        [DataRow(BCardEffect.MaxHpmpIncreasesMaximumHp, 10, 0)]
        [DataRow(BCardEffect.MaxHpmpDecreasesMaximumHp, -10, 0)]
        [DataRow(BCardEffect.MaxHpmpIncreasesMaximumMp, 0, 10)]
        [DataRow(BCardEffect.MaxHpmpDecreasesMaximumMp, 0, -10)]
        [DataRow(BCardEffect.RecoveryMaxHpIncreased, 10, 0)]
        [DataRow(BCardEffect.RecoveryMaxHpDecreased, -10, 0)]
        [DataRow(BCardEffect.RecoveryMaxMpIncreased, 0, 10)]
        [DataRow(BCardEffect.RecoveryMaxMpDecreased, 0, -10)]
        [DataRow(BCardEffect.NoDefeatAndNoDamageMaxHpIncreased, 10, 0)]
        [DataRow(BCardEffect.NoDefeatAndNoDamageMaxHpDecreased, -10, 0)]
        public void APercentCardScalesTheMaxima(BCardEffect effect, int hpPercent, int mpPercent)
        {
            WearHatWith(Card(effect, 10));

            Assert.AreEqual(_bareHp + _bareHp * hpPercent / 100, _session.Character.MaxHp);
            Assert.AreEqual(_bareMp + _bareMp * mpPercent / 100, _session.Character.MaxMp);
        }

        [TestMethod]
        public void ALevelScaledCardMultipliesByTheLevel()
        {
            WearHatWith(Card(BCardEffect.MaxHpmpMaximumHpIncreased, 3, levelScaled: true));

            Assert.AreEqual(_bareHp + 3 * Math.Max(1, (int)_session.Character.Level), _session.Character.MaxHp);
        }

        [TestMethod]
        public void ALevelDividedCardGivesAtLeastOne()
        {
            WearHatWith(Card(BCardEffect.MaxHpmpMaximumMpIncreased, 200, levelScaled: true, levelDivided: true));

            Assert.AreEqual(_bareMp + 1, _session.Character.MaxMp);
        }

        [TestMethod]
        public void ACardOfAnotherTypeLeavesTheMaximaAlone()
        {
            var card = Card(BCardEffect.MaxHpmpMaximumHpIncreased, 100);
            card.Type = BCardType.CardType.SpecialAttack;
            WearHatWith(card);

            Assert.AreEqual(_bareHp, _session.Character.MaxHp);
            Assert.AreEqual(_bareMp, _session.Character.MaxMp);
        }

        [TestMethod]
        public void TheMaximaNeverDropBelowOne()
        {
            WearHatWith(Card(BCardEffect.MaxHpmpMaximumHpmpDecreased, 1_000_000));

            Assert.AreEqual(1, _session.Character.MaxHp);
            Assert.AreEqual(1, _session.Character.MaxMp);
        }

        [TestMethod]
        public async Task ANotifiedRefreshSendsTheStatBarOnlyWhenSomethingChanged()
        {
            _session.LastPackets.Clear();
            await Service().RefreshAndNotifyAsync(_session.Character);
            Assert.IsFalse(_session.LastPackets.OfType<StatPacket>().Any());

            _session.Character.Level += 5;
            await Service().RefreshAndNotifyAsync(_session.Character);

            PacketAssert.AreEqual(_session.Character.GenerateStat(), _session.LastPackets.OfType<StatPacket>().Single());
        }

        [TestMethod]
        [DataRow(0, 100, 1000, 20, 0)]
        [DataRow(100, 0, 1000, 20, 0)]
        [DataRow(100, 1000, 20, 0, 20)]
        [DataRow(100, 1000, 20, 50, 20)]
        [DataRow(400, 1000, 50, 50, 100)]
        [DataRow(600, 1000, 50, 50, 0)]
        public void TheAdditionalBoostStopsAtItsCeiling(int additional, int maximum, int percent, int cap, int expected)
        {
            Assert.AreEqual(expected, VitalityService.BoostedAddition(additional, maximum, percent, cap));
        }
    }
}
