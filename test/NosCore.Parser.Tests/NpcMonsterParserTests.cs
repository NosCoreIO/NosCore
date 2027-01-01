//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.MateHpService;
using NosCore.Algorithm.MateMpService;
using NosCore.Algorithm.MonsterStatService;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.Data.Enumerations.Map;
using NosCore.Database.Entities;
using NosCore.Parser.Parsers;
using NosCore.Shared.I18N;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class NpcMonsterParserTests
    {
        private Mock<ILogLanguageLocalizer<LogLanguageKey>> _logLanguageMock;
        private Mock<IDao<SkillDto, short>> _skillDaoMock;
        private Mock<IDao<BCardDto, int>> _bCardDaoMock;
        private Mock<IDao<DropDto, short>> _dropDaoMock;
        private Mock<IDao<NpcMonsterSkillDto, long>> _npcMonsterSkillDaoMock;
        private Mock<IDao<NpcMonsterDto, short>> _npcMonsterDaoMock;
        private static readonly MonsterStatService MonsterStats = new(new MateHpService(), new MateMpService());
        private readonly TempFolder _tempFolder = new();
        private List<NpcMonsterDto> _savedMonsters;

        [TestInitialize]
        public void Setup()
        {
            _logLanguageMock = new Mock<ILogLanguageLocalizer<LogLanguageKey>>();
            _skillDaoMock = DaoMock.Create<SkillDto, short>();
            _bCardDaoMock = DaoMock.Create<BCardDto, int>();
            _dropDaoMock = DaoMock.Create<DropDto, short>();
            _npcMonsterSkillDaoMock = DaoMock.Create<NpcMonsterSkillDto, long>();
            _npcMonsterDaoMock = DaoMock.Create<NpcMonsterDto, short>();
            _savedMonsters = [];

            _skillDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<SkillDto>());
            _dropDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<DropDto>());

            _npcMonsterDaoMock
                .Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<NpcMonsterDto>>()))
                .Callback<IEnumerable<NpcMonsterDto>>(m => _savedMonsters.AddRange(m))
                .ReturnsAsync(true);
            _bCardDaoMock.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<BCardDto>>())).ReturnsAsync(true);
            _dropDaoMock.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<DropDto>>())).ReturnsAsync(true);
            _npcMonsterSkillDaoMock.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<NpcMonsterSkillDto>>())).ReturnsAsync(true);
        }

        [TestCleanup]
        public void Cleanup() => _tempFolder.Dispose();

        private static string BuildMonster(short vnum, string name, byte level, byte race = 0, byte raceType = 0,
            int hp = 0, int mp = 0, int xp = 0, int jxp = 0, byte armorLvl = 1, byte weaponLvl = 1, byte weaponType = 0,
            string weaponModifiers = "0\t0\t0\t0\t0", string armorModifiers = "0\t0\t0\t0", byte attackClass = 0,
            long etc = 0, string winfo = "0\t0\t0", string ainfo = "0\t0", string preatt = "0\t0\t0\t0\t0\t0",
            string setting = "0\t0\t0\t0\t0\t0", string? mode = null, string? basic = null, string? card = null,
            string petInfo = "0\t0\t0\t0\t0", string? item = null, byte heroLevel = 0, string? skill = null)
        {
            var zeros50 = string.Join("\t", Enumerable.Repeat("0", 50));
            var zeros20 = string.Join("\t", Enumerable.Repeat("0", 20));
            var zeros60 = string.Join("\t", Enumerable.Repeat("0", 60));
            var zeros15 = string.Join("\t", Enumerable.Repeat("0", 15));
            var zeros32 = string.Join("\t", Enumerable.Repeat("0", 32));
            return
                $"\tVNUM\t{vnum}\r\n" +
                $"\tNAME\t{name}\r\n" +
                $"\tLEVEL\t{level}\r\n" +
                $"\tRACE\t{race}\t{raceType}\t{heroLevel}\r\n" +
                $"\tATTRIB\t0\t0\t0\t0\t0\t0\r\n" +
                $"\tHP/MP\t{hp}\t{mp}\r\n" +
                $"\tEXP\t{xp}\t{jxp}\r\n" +
                $"\tPREATT\t{preatt}\r\n" +
                $"\tSETTING\t{setting}\r\n" +
                $"\tETC\t{etc}\t0\t0\t0\t0\t0\t0\t0\r\n" +
                $"\tPETINFO\t{petInfo}\r\n" +
                $"\tEFF\t0\t0\t0\r\n" +
                $"\tZSKILL\t{attackClass}\t0\t0\t0\t0\t0\r\n" +
                $"\tWINFO\t{winfo}\r\n" +
                $"\tWEAPON\t{weaponLvl}\t{weaponType}\t{weaponModifiers}\r\n" +
                $"\tAINFO\t{ainfo}\r\n" +
                $"\tARMOR\t{armorLvl}\t{armorModifiers}\r\n" +
                $"\tSKILL\t{skill ?? zeros15}\r\n" +
                $"\tPARTNER\t{zeros20}\r\n" +
                $"\tBASIC\t{basic ?? zeros50}\r\n" +
                $"\tCARD\t{card ?? zeros20}\r\n" +
                $"\tMODE\t{mode ?? zeros32}\r\n" +
                $"\tITEM\t{item ?? zeros60}\r\n" +
                "#========================================================\r\n";
        }

        [TestMethod]
        public async Task NpcMonsterParser_ParsesBasicVnumAndName()
        {
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(1, "testmob", 1));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            Assert.AreEqual(1, _savedMonsters.Count);
            Assert.AreEqual(1, _savedMonsters[0].NpcMonsterVNum);
            Assert.AreEqual("testmob", _savedMonsters[0].NameI18NKey);
        }

        [TestMethod]
        public async Task OnlyTheTwoCampfiresAndIceMachineHaveCookingDialogs()
        {
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"),
                BuildMonster(956, "small", 1) + BuildMonster(957, "large", 1)
                + BuildMonster(958, "other", 1) + BuildMonster(959, "ice", 1));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            CollectionAssert.AreEqual(new short?[] { 10023, 10024, null, 10026 },
                _savedMonsters.OrderBy(n => n.NpcMonsterVNum).Select(n => n.CookingDialog).ToArray());
        }

        [TestMethod]
        [DataRow((short)1346, (short)1875)]
        [DataRow((short)1347, (short)1876)]
        public async Task NpcMonsterParser_ALockedChestNeedsItsKey(short chest, short key)
        {
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(chest, "Chest", 0, race: 8, raceType: 7,
                etc: 2049, petInfo: "1\t17999\t1\t5\t0"));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            var saved = _savedMonsters.Single();
            Assert.AreEqual(key, saved.VNumRequired);
            Assert.IsFalse(saved.CanCollect);
        }

        [TestMethod]
        public async Task NpcMonsterParser_AnEmptyDropSlotDoesNotHideTheSlotsAfterIt()
        {
            var item = string.Join("\t", new[] { "-1", "12000", "1", "1076", "70000", "1" }
                .Concat(Enumerable.Repeat("-1\t0\t0", 18)));
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(140, "zts140e", 28, item: item));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            var drops = new List<DropDto>();
            _dropDaoMock.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<DropDto>>()))
                .Callback<IEnumerable<DropDto>>(d => drops.AddRange(d))
                .ReturnsAsync(true);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            var drop = drops.Single();
            Assert.AreEqual(1076, drop.VNum);
            Assert.AreEqual(70000, drop.DropChance);
        }

        [TestMethod]
        public async Task NpcMonsterParser_AnEmptySkillSlotDoesNotHideTheSlotsAfterIt()
        {
            _skillDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(
            [
                new SkillDto { SkillVNum = 1214, SkillType = 4 },
                new SkillDto { SkillVNum = 1215, SkillType = 4 },
                new SkillDto { SkillVNum = 1219, SkillType = 4 },
            ]);
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(1058, "Grenigas", 95,
                skill: "0\t0\t0\t1214\t100\t0\t1215\t75\t0\t1219\t100\t0\t0\t0\t0"));

            CollectionAssert.AreEqual(new[] { (1214, 100), (1215, 75), (1219, 100) }, await ImportedSkillsAsync());
        }

        [TestMethod]
        public async Task NpcMonsterParser_ALeftoverPassiveIsNoMonsterSkill()
        {
            _skillDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(
            [
                new SkillDto { SkillVNum = 477, SkillType = 4 },
                new SkillDto { SkillVNum = 100, SkillType = 0 },
            ]);
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(183, "Bird", 70,
                skill: "477\t11\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t100\t2\t0"));

            CollectionAssert.AreEqual(new[] { (477, 11) }, await ImportedSkillsAsync());
        }

        private async Task<(int SkillVNum, int Rate)[]> ImportedSkillsAsync()
        {
            var skills = new List<NpcMonsterSkillDto>();
            _npcMonsterSkillDaoMock.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<NpcMonsterSkillDto>>()))
                .Callback<IEnumerable<NpcMonsterSkillDto>>(s => skills.AddRange(s))
                .ReturnsAsync(true);
            await new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats)
                .InsertNpcMonstersAsync(_tempFolder);

            return skills.Select(s => ((int)s.SkillVNum, (int)s.Rate)).ToArray();
        }

        [TestMethod]
        [DataRow((short)2566)]
        [DataRow((short)2567)]
        public async Task ThePossessedCrusadersCarryTheItemsTheirCaptainAsksFor(short crusader)
        {
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(crusader, "Crusader", 91));
            var drops = new List<DropDto>();
            _dropDaoMock.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<DropDto>>()))
                .Callback<IEnumerable<DropDto>>(d => drops.AddRange(d))
                .ReturnsAsync(true);

            await new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats)
                .InsertNpcMonstersAsync(_tempFolder);

            CollectionAssert.AreEquivalent(new short[] { 5864, 5865 }, drops.Where(d => d.MonsterVNum == crusader).Select(d => d.VNum).ToArray());
        }

        [TestMethod]
        [DataRow((short)543, 13_000)]
        [DataRow((short)727, 2_800)]
        [DataRow((short)154, 50)]
        public async Task NpcMonsterParser_AFrostLandMonsterKeepsItsExperienceDespiteItsNegativeColumn(short vnum, int experience)
        {
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(vnum, "mob", 35, xp: -2_400));

            await new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats)
                .InsertNpcMonstersAsync(_tempFolder);

            Assert.AreEqual(experience, _savedMonsters.Single().Xp);
        }

        [TestMethod]
        public async Task NpcMonsterParser_ASlotThatGivesNoneOfItsItemDropsNothing()
        {
            var item = string.Join("\t", new[] { "4030", "300", "0", "2394", "500", "1" }
                .Concat(Enumerable.Repeat("-1\t0\t0", 18)));
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(1010, "zts1010e", 60, item: item));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            var drops = new List<DropDto>();
            _dropDaoMock.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<DropDto>>()))
                .Callback<IEnumerable<DropDto>>(d => drops.AddRange(d))
                .ReturnsAsync(true);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            Assert.AreEqual(2394, drops.Single().VNum);
        }

        [TestMethod]
        public async Task NpcMonsterParser_ARerunBringsTheStoredDropsInLineWithTheItemRow()
        {
            var item = string.Join("\t", new[] { "1076", "70000", "1", "2425", "5000", "1", "2425", "1000", "2" }
                .Concat(Enumerable.Repeat("-1\t0\t0", 17)));
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(140, "zts140e", 28, item: item));
            _dropDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<DropDto>
            {
                new() { DropId = 1, MonsterVNum = 140, VNum = 1076, DropChance = 12000, Amount = 1 },
                new() { DropId = 2, MonsterVNum = 140, VNum = 2000, DropChance = 5000, Amount = 1 },
                new() { DropId = 3, MonsterVNum = 141, VNum = 2000, DropChance = 5000, Amount = 1 },
            });
            var saved = new List<DropDto>();
            var deleted = new List<short>();
            _dropDaoMock.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<DropDto>>()))
                .Callback<IEnumerable<DropDto>>(d => saved.AddRange(d))
                .ReturnsAsync(true);
            _dropDaoMock.Setup(x => x.TryDeleteAsync(It.IsAny<IEnumerable<short>>()))
                .Callback<IEnumerable<short>>(d => deleted.AddRange(d))
                .ReturnsAsync(new List<DropDto>());
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            CollectionAssert.AreEqual(new List<short> { 2 }, deleted);
            Assert.AreEqual(70000, saved.Single(s => s.VNum == 1076 && s.DropId == 1).DropChance);
            CollectionAssert.AreEquivalent(new[] { (5000, 1), (1000, 2) },
                saved.Where(s => s.VNum == 2425).Select(s => (s.DropChance, s.Amount)).ToArray());
        }

        [TestMethod]
        public async Task NpcMonsterParser_APetsStarRatingIsTheLastPetInfoColumn()
        {
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"),
                BuildMonster(709, "zts5579e", 1, race: 2, raceType: 1, petInfo: "12\t13\t2\t0\t4")
                + BuildMonster(212, "zts212e", 1, petInfo: "1\t0\t0\t0\t0"));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            Assert.AreEqual(4, _savedMonsters.Single(s => s.NpcMonsterVNum == 709).BaseStarRating);
            Assert.AreEqual(0, _savedMonsters.Single(s => s.NpcMonsterVNum == 212).BaseStarRating);
        }

        [TestMethod]
        public async Task NpcMonsterParser_AStationaryMonsterTakesItsUpgradesFromTheUpgradeColumns()
        {
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(396, "zts396e", 10,
                etc: 1, winfo: "1\t0\t5", ainfo: "0\t3"));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            var monster = _savedMonsters.Single();
            Assert.AreEqual(5, monster.AttackUpgrade);
            Assert.AreEqual(3, monster.DefenceUpgrade);
        }

        [TestMethod]
        public async Task NpcMonsterParser_EtcBit30MarksAMapBoss()
        {
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"),
                BuildMonster(284, "zts284e", 55, etc: 1073744960) + BuildMonster(27, "zts27e", 14, etc: 1028));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            Assert.AreEqual(MonsterType.Boss, _savedMonsters.Single(m => m.NpcMonsterVNum == 284).MonsterType);
            Assert.AreEqual(MonsterType.Unknown, _savedMonsters.Single(m => m.NpcMonsterVNum == 27).MonsterType);
        }

        [TestMethod]
        public async Task NpcMonsterParser_TheThirdRaceColumnIsTheChampionLevel()
        {
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"),
                BuildMonster(1619, "zts1619e", 98, race: 3, raceType: 3, heroLevel: 100) + BuildMonster(27, "zts27e", 14));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            Assert.AreEqual(100, _savedMonsters.Single(m => m.NpcMonsterVNum == 1619).HeroLevel);
            Assert.AreEqual(0, _savedMonsters.Single(m => m.NpcMonsterVNum == 27).HeroLevel);
        }

        [TestMethod]
        public async Task NpcMonsterParser_EtcBit11MarksAMonsterThatCannotBeMoved()
        {
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"),
                BuildMonster(1619, "zts1619e", 98, etc: 2048) + BuildMonster(166, "zts166e", 30, etc: 4));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            Assert.IsTrue(_savedMonsters.Single(m => m.NpcMonsterVNum == 1619).CantBeMoved);
            Assert.IsFalse(_savedMonsters.Single(m => m.NpcMonsterVNum == 166).CantBeMoved);
        }

        [TestMethod]
        public async Task NpcMonsterParser_ReadsEveryBasicGroupAndTheCardSubtypes()
        {
            var basic = string.Join("\t", new[] { "0", "0", "0", "0", "0", "11", "-380", "300", "1", "0" }
                .Concat(Enumerable.Repeat("0", 40)));
            var card = string.Join("\t", new[] { "26", "4", "12540", "1", "0", "0", "0", "0", "0", "0", "26", "8", "144", "0", "0", "0", "0", "0", "0", "0" });
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(1490, "zts1490e", 60, basic: basic, card: card));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            var saved = new List<BCardDto>();
            _bCardDaoMock.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<BCardDto>>()))
                .Callback<IEnumerable<BCardDto>>(cards => saved.AddRange(cards))
                .ReturnsAsync(true);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            CollectionAssert.AreEquivalent(new[] { "0 11/22 95 75", "1 26/21 1 3135", "3 26/11 2 36" },
                saved.Select(b => $"{b.Slot} {b.Type:D}/{b.SubType} {b.FirstData} {b.SecondData}").ToArray());
        }

        [TestMethod]
        public async Task NpcMonsterParser_AThornwalkersBlackoutLandsOnWhatItHits()
        {
            var basic = string.Join("\t", new[] { "25", "24", "28", "0", "1", "25", "400", "372", "0", "2" }
                .Concat(Enumerable.Repeat("0", 40)));
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(67, "zts68e", 39, basic: basic));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            var saved = new List<BCardDto>();
            _bCardDaoMock.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<BCardDto>>()))
                .Callback<IEnumerable<BCardDto>>(cards => saved.AddRange(cards))
                .ReturnsAsync(true);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            var blackout = saved.Single(b => b.SecondData == 7);
            Assert.AreEqual(6, blackout.FirstData);
            Assert.AreEqual(BCardRecipient.Enemy, blackout.Recipient);
            Assert.AreEqual(BCardRecipient.Caster, saved.Single(b => b.SecondData == 93).Recipient);
        }

        [TestMethod]
        public async Task NpcMonsterParser_OnlyAGatheringObjectCanBeCollected()
        {
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"),
                BuildMonster(915, "zts513e", 0, race: 8, raceType: 4, etc: -2147481593)
                + BuildMonster(862, "zts397e", 0, race: 8, raceType: 7, etc: -2147481593)
                + BuildMonster(1271, "zts1205e", 0, race: 8, raceType: 8, etc: -2147481593)
                + BuildMonster(861, "zts396e", 0, race: 8, raceType: 5, etc: -2147481593)
                + BuildMonster(45, "zts46e", 8, etc: 3));
            var world = await TestWorld.CreateAsync();
            world.Inject<ILoggerFactory>(NullLoggerFactory.Instance);
            world.Inject<IDao<BCardDto, int>>(world.Create<Dao<BCard, BCardDto, int>>());
            world.Inject<IDao<DropDto, short>>(world.Create<Dao<Drop, DropDto, short>>());
            world.Inject<IDao<NpcMonsterSkillDto, long>>(world.Create<Dao<NpcMonsterSkill, NpcMonsterSkillDto, long>>());
            var npcMonsterDao = world.Freeze<Mock<IDao<NpcMonsterDto, short>>>();
            var saved = new List<NpcMonsterDto>();
            npcMonsterDao
                .Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<NpcMonsterDto>>()))
                .Callback<IEnumerable<NpcMonsterDto>>(m => saved.AddRange(m))
                .ReturnsAsync(true);
            await world.Create<NpcMonsterParser>().InsertNpcMonstersAsync(_tempFolder);

            CollectionAssert.AreEquivalent(new short[] { 862, 1271 },
                saved.Where(m => m.CanCollect).Select(m => m.NpcMonsterVNum).ToArray());
        }

        [TestMethod]
        public async Task NpcMonsterParser_DeduplicatesByVNum()
        {
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"),
                BuildMonster(5, "first", 1) + BuildMonster(5, "duplicate", 1));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            Assert.AreEqual(1, _savedMonsters.Count);
        }

        [TestMethod]
        public async Task NpcMonsterParser_GivesASummonedHeroTheEffectOfItsBlow()
        {
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(2397, "hero", 1));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            Assert.AreEqual(8671, _savedMonsters.Single().BasicSkill);
        }

        [TestMethod]
        public async Task NpcMonsterParser_LevelFieldParsedCorrectly()
        {
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(10, "leveltest", 42));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            Assert.AreEqual(1, _savedMonsters.Count);
            Assert.AreEqual(42, _savedMonsters[0].Level);
        }

        [TestMethod]
        public async Task NpcMonsterParser_StatsMatchThePublishedOnesForARace2MonsterInHigherLevelArmour()
        {
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(145, "zts145e", 41, race: 2,
                armorLvl: 44, armorModifiers: "0\t-20\t0\t0", weaponLvl: 44, weaponType: 1, weaponModifiers: "20\t25\t0\t0\t50"));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            var monster = _savedMonsters.Single();
            Assert.AreEqual(3493, monster.MaxHp);
            Assert.AreEqual(580, monster.MaxMp);
            Assert.AreEqual(136, monster.CloseDefence);
            Assert.AreEqual(120, monster.DistanceDefence);
            Assert.AreEqual(120, monster.MagicDefence);
            Assert.AreEqual(246, monster.DefenceDodge);
            Assert.AreEqual(247, monster.DamageMinimum);
            Assert.AreEqual(330, monster.DamageMaximum);
            Assert.AreEqual(242, monster.Concentrate);
            Assert.AreEqual(4, monster.CriticalChance);
            Assert.AreEqual(120, monster.CriticalRate);
            Assert.AreEqual(2870, monster.Xp);
            Assert.AreEqual(120, monster.JobXp);
        }

        [TestMethod]
        public async Task NpcMonsterParser_RangedMonsterGetsItsDamageAndANegativeExpLowersTheAward()
        {
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(2666, "zts2666e", 81, race: 5,
                xp: -4670, jxp: -55, armorLvl: 81, weaponLvl: 81, weaponType: 8, weaponModifiers: "0\t50\t0\t5\t50", attackClass: 1));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            var monster = _savedMonsters.Single();
            Assert.AreEqual(7970, monster.MaxHp);
            Assert.AreEqual(1494, monster.MaxMp);
            Assert.AreEqual(347, monster.DamageMinimum);
            Assert.AreEqual(533, monster.DamageMaximum);
            Assert.AreEqual(482, monster.Concentrate);
            Assert.AreEqual(9, monster.CriticalChance);
            Assert.AreEqual(120, monster.CriticalRate);
            Assert.AreEqual(213, monster.CloseDefence);
            Assert.AreEqual(415, monster.DefenceDodge);
            Assert.AreEqual(1000, monster.Xp);
            Assert.AreEqual(50, monster.JobXp);
        }

        [TestMethod]
        public async Task NpcMonsterParser_ANegativeExpLargerThanTheAwardGivesNothing()
        {
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(2667, "zts2667e", 10, race: 0,
                xp: -700, jxp: -200, armorLvl: 10, weaponLvl: 10));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            var monster = _savedMonsters.Single();
            Assert.AreEqual(0, monster.Xp);
            Assert.AreEqual(0, monster.JobXp);
        }

        [TestMethod]
        public async Task NpcMonsterParser_ImportsABossWhoseSizeAndRangesOutgrowAByte()
        {
            var mode = string.Join("\t", Enumerable.Repeat("0", 29).Append("462").Append("0").Append("0"));
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(563, "zts649e", 80, race: 3,
                weaponLvl: 80, weaponType: 25, weaponModifiers: "420\t500\t100\t-40\t100", preatt: "1\t0\t1000\t0\t36000",
                setting: "563\t0\t0\t250\t2\t0", mode: mode));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            var monster = _savedMonsters.Single();
            Assert.AreEqual(250, monster.SpriteSize);
            Assert.AreEqual(1000, monster.NoticeRange);
            Assert.AreEqual(462, monster.CModeVNum);
            Assert.AreEqual(0, monster.CriticalChance);
        }

        // MODE ends with seven settings after four BCard groups and five empty columns; the last
        // one is negative on a pet that blesses its owner.
        // A Mokan Warrior's MODE group: an 80% chance (320 decoded) of card 211 (844 / 4).
        [TestMethod]
        public async Task NpcMonsterParser_ImportsTheModeGroupsAsModeCards()
        {
            var mode = string.Join("\t", new[] { "25", "320", "844", "0", "0" }.Concat(Enumerable.Repeat("0", 22)).Concat(["0", "0", "40", "0", "0", "0", "0"]));
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(559, "zts559e", 30, mode: mode));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            var saved = new List<BCardDto>();
            _bCardDaoMock.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<BCardDto>>()))
                .Callback<IEnumerable<BCardDto>>(cards => saved.AddRange(cards))
                .ReturnsAsync(true);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            var card = saved.Single();
            Assert.AreEqual(BCardSlots.Mode, card.Slot);
            Assert.AreEqual(BCardEffect.BuffChanceCausing, card.Effect());
            Assert.AreEqual(80, card.FirstData);
            Assert.AreEqual(211, card.SecondData);
        }

        [TestMethod]
        public async Task NpcMonsterParser_ReadsTheModeSettingsFromTheirOwnColumns()
        {
            var mode = string.Join("\t", Enumerable.Repeat("0", 25).Concat(["1", "2", "50", "3", "482", "4", "-840"]));
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(709, "zts709e", 1, mode: mode));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            var monster = _savedMonsters.Single();
            Assert.IsTrue(monster.AlwaysActive);
            Assert.AreEqual(2, monster.Limiter);
            Assert.AreEqual(50, monster.HpThreshold);
            Assert.AreEqual(3, monster.RangeThreshold);
            Assert.AreEqual(482, monster.CModeVNum);
            Assert.AreEqual(4, monster.CellMinRange);
            Assert.AreEqual(840, monster.OwnerBlessingCardId);
            Assert.AreEqual(0, monster.HitsToKill);
        }

        [TestMethod]
        public async Task NpcMonsterParser_ReadsAPositiveLastModeSettingAsTheHitsThatKill()
        {
            var mode = string.Join("\t", Enumerable.Repeat("0", 31).Append("28"));
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(2611, "zts2611e", 68, mode: mode));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            var monster = _savedMonsters.Single();
            Assert.AreEqual(28, monster.HitsToKill);
            Assert.AreEqual(0, monster.OwnerBlessingCardId);
        }

        [TestMethod]
        public async Task NpcMonsterParser_TakesTheHitsThatKillABrokenSealFromTheTable()
        {
            File.WriteAllText(Path.Combine(_tempFolder, "monster.dat"), BuildMonster(2555, "zts4899e", 90));
            var parser = new NpcMonsterParser(_skillDaoMock.Object, _bCardDaoMock.Object, _dropDaoMock.Object,
                _npcMonsterSkillDaoMock.Object, _npcMonsterDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object, MonsterStats);
            await parser.InsertNpcMonstersAsync(_tempFolder);

            Assert.AreEqual(30, _savedMonsters.Single().HitsToKill);
        }
    }
}
