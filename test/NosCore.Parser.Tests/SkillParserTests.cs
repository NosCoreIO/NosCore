//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Tests.Shared;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class SkillParserTests
    {
        private Mock<ILogLanguageLocalizer<LogLanguageKey>> _logLanguageMock;
        private Mock<IDao<SkillDto, short>> _skillDaoMock;
        private Mock<IDao<BCardDto, int>> _bCardDaoMock;
        private Mock<IDao<ComboDto, int>> _comboDaoMock;
        private readonly TempFolder _tempFolder = new();
        private List<SkillDto> _savedSkills;
        private List<BCardDto> _savedBCards;
        private List<ComboDto> _savedCombos;

        [TestInitialize]
        public void Setup()
        {
            _logLanguageMock = new Mock<ILogLanguageLocalizer<LogLanguageKey>>();
            _skillDaoMock = DaoMock.Create<SkillDto, short>();
            _bCardDaoMock = DaoMock.Create<BCardDto, int>();
            _comboDaoMock = DaoMock.Create<ComboDto, int>();
            _savedSkills = [];
            _savedBCards = [];
            _savedCombos = [];

            _skillDaoMock
                .Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<SkillDto>>()))
                .Callback<IEnumerable<SkillDto>>(skills => _savedSkills.AddRange(skills))
                .ReturnsAsync(true);

            _bCardDaoMock
                .Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<BCardDto>>()))
                .Callback<IEnumerable<BCardDto>>(cards => _savedBCards.AddRange(cards))
                .ReturnsAsync(true);

            _comboDaoMock
                .Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<ComboDto>>()))
                .Callback<IEnumerable<ComboDto>>(combos => _savedCombos.AddRange(combos))
                .ReturnsAsync(true);
        }

        [TestCleanup]
        public void Cleanup() => _tempFolder.Dispose();

        private void CreateTestFile(string content)
        {
            File.WriteAllText(Path.Combine(_tempFolder, "Skill.dat"), content);
        }

        private static string CreateSkillData(
            short skillVNum = 1,
            string name = "TestSkill",
            byte skillType = 0,
            short castId = 0,
            byte classType = 0,
            byte type = 0,
            byte element = 0,
            byte cpCost = 0,
            int price = 0,
            short castEffect = 0,
            short castAnimation = 0,
            short effect = 0,
            short attackAnimation = 0,
            byte targetType = 0,
            byte hitType = 0,
            byte range = 0,
            short targetRange = 0,
            short upgradeSkill = 0,
            short upgradeType = 0,
            short dataThird = 0,
            short castTime = 0,
            short cooldown = 0,
            short mpCost = 0,
            short itemVNum = 0,
            byte levelMinimum = 0,
            string fcombo = "0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0",
            (int dx, int dy)[]? cells = null,
            (int dx, int dy)[]? tailCells = null,
            bool cellsAroundTarget = false,
            string firstBasic = "0\t0\t0\t0\t0\t0",
            byte kind = 0)
        {
            return $"\tVNUM\t{skillVNum}\r\n" +
                   $"\tNAME\t{name}\r\n" +
                   $"\tTYPE\t{skillType}\t{castId}\t{classType}\t{type}\t0\t{element}\t0\r\n" +
                   $"\tCOST\t{cpCost}\t{price}\t0{Triples(tailCells, 30)}\r\n" +
                   $"\tLEVEL\t{levelMinimum}\t-1\t-1\t-1\t-1\r\n" +
                   $"\tEFFECT\t0\t{castEffect}\t{castAnimation}\t{effect}\t{attackAnimation}\t0\t0\t0\t0\r\n" +
                   $"\tTARGET\t{targetType}\t{hitType}\t{range}\t{targetRange}\t{kind}\r\n" +
                   $"\tDATA\t{upgradeSkill}\t{upgradeType}\t{dataThird}\t0\t{castTime}\t{cooldown}\t0\t0\t{mpCost}\t0\t{itemVNum}\t0\t0\t0\t0\r\n" +
                   $"\tBASIC\t{firstBasic}\r\n" +
                   "\tBASIC\t1\t0\t0\t0\t0\t0\r\n" +
                   "\tBASIC\t2\t0\t0\t0\t0\t0\r\n" +
                   "\tBASIC\t3\t0\t0\t0\t0\t0\r\n" +
                   "\tBASIC\t4\t0\t0\t0\t0\t0\r\n" +
                   $"\tFCOMBO\t{fcombo}\r\n" +
                   $"\tCELL\t8\t8{Triples(cells, 30)}\t{(cellsAroundTarget ? 1 : 0)}\r\n" +
                   "\tZ_DESC\t0\r\n" +
                   "#=========================================================";
        }

        private static string Triples((int dx, int dy)[]? cells, int slots)
        {
            var sb = new System.Text.StringBuilder();
            for (var i = 0; i < slots; i++)
            {
                if ((cells != null) && (i < cells.Length))
                {
                    sb.Append($"\t{cells[i].dx}\t{cells[i].dy}\t1");
                }
                else
                {
                    sb.Append("\t0\t0\t0");
                }
            }

            return sb.ToString();
        }

        // A line of `length` cells straight in front of the caster: dy negative is forward.
        private static (int dx, int dy)[] Line(int length, int dx = 0)
        {
            var cells = new (int, int)[length];
            for (var i = 0; i < length; i++)
            {
                cells[i] = (dx, -length + i);
            }

            return cells;
        }

        private async Task<SkillDto> ParseOneAsync(string content)
        {
            CreateTestFile(content);
            var parser = new SkillParser(_bCardDaoMock.Object, _comboDaoMock.Object,
                _skillDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.InsertSkillsAsync(_tempFolder);
            Assert.AreEqual(1, _savedSkills.Count);
            return _savedSkills[0];
        }

        private async Task<List<SkillDto>> ParseAllAsync(string content)
        {
            CreateTestFile(content);
            var parser = new SkillParser(_bCardDaoMock.Object, _comboDaoMock.Object,
                _skillDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.InsertSkillsAsync(_tempFolder);
            return _savedSkills;
        }

        [TestMethod]
        [DataRow(0, 0, true, DisplayName = "A line of the skill itself")]
        [DataRow(2, 0, true, DisplayName = "An attack's line for its caster")]
        [DataRow(2, 2, false, DisplayName = "A support skill's line for its caster's side")]
        [DataRow(1, 0, false, DisplayName = "A line for the target")]
        [DataRow(3, 0, false, DisplayName = "A line for everyone hit")]
        [DataRow(4, 0, false, DisplayName = "A line for everyone in the area")]
        public async Task TheLastColumnOfALineTellsWhoItLandsOn(int recipient, int kind, bool onCaster)
        {
            await ParseOneAsync(CreateSkillData(skillVNum: 746, skillType: 4, kind: (byte)kind,
                firstBasic: $"0\t25\t0\t40\t20\t{recipient}"));

            var line = _savedBCards.Single();
            Assert.AreEqual(((BCardRecipient)recipient, onCaster), (line.Recipient, line.AppliesToCaster));
        }

        // Lunar Eclipse's own line says which effect follows but leaves both cards out.
        [TestMethod]
        public async Task ALineThatNamesNoCardGetsItsCards()
        {
            await ParseOneAsync(CreateSkillData(skillVNum: 1614, skillType: 1, firstBasic: "0\t92\t3\t0\t0\t4"));

            var line = _savedBCards.Single(b => b.Effect() == BCardEffect.TriggerBoundByFullMoonLight);
            Assert.AreEqual((699, 700, false), (line.FirstData, line.SecondData, line.AppliesToCaster));
        }

        [TestMethod]
        [DataRow((short)1122, "0\t68\t0\t400\t4500\t0", 1125, 3, DisplayName = "Lightning Reload")]
        [DataRow((short)1136, "0\t68\t0\t400\t4556\t0", 1139, 5, DisplayName = "Blade Changer")]
        public async Task AnEndlessChainGetsItsLength(short skillVNum, string line, int followUp, int length)
        {
            await ParseOneAsync(CreateSkillData(skillVNum: skillVNum, skillType: 1, firstBasic: line));

            var card = _savedBCards.Single(b => b.Effect() == BCardEffect.MeditationSkillCausingChance);
            Assert.AreEqual((100, followUp, length), (card.FirstData, card.SecondData, card.ThirdData));
        }

        [TestMethod]
        public async Task ThePetTrainersWhipCannotKill()
        {
            await ParseOneAsync(CreateSkillData(skillVNum: 1786, skillType: 1));

            Assert.AreEqual(BCardEffect.NoDefeatAndNoDamageDecreaseHpNoKill, _savedBCards.Single().Effect());
        }

        [TestMethod]
        [DataRow((short)1062, true)]
        [DataRow((short)1063, false)]
        public async Task ASkillWhoseCooldownCannotBeReducedSaysSo(short skillVNum, bool isFixed)
        {
            await ParseOneAsync(CreateSkillData(skillVNum: skillVNum, skillType: 1));

            Assert.AreEqual(isFixed, _savedBCards.Any(b => b.Effect() == BCardEffect.SpecialDamageAndExplosionsCooldownNotReducible));
        }

        [TestMethod]
        [DataRow((short)1791, (short)2672, DisplayName = "Advanced Tame")]
        [DataRow((short)1787, (short)0, DisplayName = "Tame")]
        public async Task OnlyAdvancedTameSpendsALure(short skillVNum, short expected)
        {
            var skill = await ParseOneAsync(CreateSkillData(skillVNum: skillVNum, skillType: 1));

            Assert.AreEqual(expected, skill.ItemVNum);
        }

        [TestMethod]
        public async Task ABuffSkillGetsTheCardThatFollowsEnlightenment()
        {
            await ParseOneAsync(CreateSkillData(skillVNum: 1609, skillType: 1));

            var line = _savedBCards.Single();
            Assert.AreEqual(BCardEffect.BuffSkillBooster, line.Effect());
            Assert.AreEqual((689, 704, true), (line.FirstData, line.SecondData, line.AppliesToCaster));
        }

        [TestMethod]
        public async Task ABonusForAnOpportunityToAttackJoinsTheSkillsOwnLine()
        {
            await ParseOneAsync(CreateSkillData(skillVNum: 1618, skillType: 1, firstBasic: "0\t26\t1\t8\t3896\t0"));

            CollectionAssert.AreEqual(new[] { (2, 974, 0), (2, 974, 703) },
                _savedBCards.Where(b => b.Effect() == BCardEffect.SummonsSummons)
                    .Select(b => (b.FirstData, b.SecondData, (int)b.ThirdData)).OrderBy(b => b.Item3).ToArray());
        }

        [TestMethod]
        public async Task LunarSlicesBonusGrowsWithTheLevel()
        {
            await ParseOneAsync(CreateSkillData(skillVNum: 1612, skillType: 1));

            var line = _savedBCards.Single();
            Assert.AreEqual((BCardEffect.DrainAndStealLeechEnemyMp, 100, 75, 703, true),
                (line.Effect(), line.FirstData, line.SecondData, (int)line.ThirdData, line.IsSecondLevelScaled));
        }

        // Every specialist skill line reads LEVEL 0. Locking them all behind an unreachable level
        // left a transformed character with no skill at all, not even its basic attack.
        [TestMethod]
        public async Task ASpecialistUnlocksItsSkillsInCastOrder()
        {
            var content = string.Concat(Enumerable.Range(0, 11).Select(castId =>
                CreateSkillData(skillVNum: (short)(811 + castId), castId: (short)castId, classType: 33)));

            var skills = await ParseAllAsync(content);

            CollectionAssert.AreEqual(new byte[] { 0, 0, 0, 0, 0, 0, 4, 8, 12, 16, 20 },
                skills.OrderBy(s => s.CastId).Select(s => s.LevelMinimum).ToArray());
        }

        // A mage's basic attack reads 240 in the file and adds 60 magic attack in game.
        [TestMethod]
        public async Task APositiveEffectValueIsStoredAQuarterOfTheFileValue()
        {
            await ParseOneAsync(CreateSkillData(skillVNum: 260, firstBasic: "0\t3\t3\t240\t0\t0"));

            var card = _savedBCards.Single();
            Assert.AreEqual(60, card.FirstData);
            Assert.IsFalse(card.IsLevelScaled);
        }

        [TestMethod]
        public async Task ALeechMarkedPerLevelKeepsItsMark()
        {
            await ParseOneAsync(CreateSkillData(skillVNum: 724, firstBasic: "0\t21\t2\t-200\t21\t0"));

            var card = _savedBCards.Single();
            Assert.AreEqual(50, card.FirstData);
            Assert.AreEqual(5, card.SecondData);
            Assert.IsTrue(card.IsSecondLevelScaled);
            Assert.IsFalse(card.IsLevelScaled);
        }

        // Two raid boss skills reach the whole map, which the file writes as an area of 9999.
        [TestMethod]
        public async Task AWholeMapSkillIsImported()
        {
            var skill = await ParseOneAsync(CreateSkillData(skillVNum: 1678, skillType: 4, classType: 31, targetType: 1, hitType: 1, targetRange: 9999));

            Assert.AreEqual(9999, skill.TargetRange);
        }

        [TestMethod]
        public async Task AClassSkillKeepsTheLevelTheFileGivesIt()
        {
            var skill = await ParseOneAsync(CreateSkillData(skillVNum: 220, castId: 8, classType: 1, levelMinimum: 15));

            Assert.AreEqual(15, skill.LevelMinimum);
        }

        [TestMethod]
        public async Task AnAdventurerSkillTaughtLaterThanTheFileSaysHasTheLevelItIsTaughtAt()
        {
            var skill = await ParseOneAsync(CreateSkillData(skillVNum: 207, castId: 7, classType: 0, levelMinimum: 12));

            Assert.IsTrue(skill.IsAdventurerSkill);
            Assert.AreEqual(14, skill.LevelMinimum);
        }

        [TestMethod]
        public async Task TheUpgradeTheStoryGivesIsAnAdventurerSkill()
        {
            var skill = await ParseOneAsync(CreateSkillData(skillVNum: 301, castId: 0, classType: 0, levelMinimum: 10));

            Assert.IsTrue(skill.IsAdventurerSkill);
        }

        // An empty CELL is the overwhelming majority - 1890 of the 1958 skills - and has to come
        // out as nothing rather than as a pattern of zero-zero cells.
        [TestMethod]
        public async Task ASkillWithNoPatternHasNoCellPattern()
        {
            var skill = await ParseOneAsync(CreateSkillData(skillVNum: 1));
            Assert.IsNull(skill.CellPattern);
        }

        // Skill 244, the archer's piercing shot: the row of eight squares in front of the caster.
        [TestMethod]
        public async Task AStraightLineComesOutAsEightPairs()
        {
            var skill = await ParseOneAsync(CreateSkillData(skillVNum: 244, cells: Line(8)));
            Assert.AreEqual("0,-8,0,-7,0,-6,0,-5,0,-4,0,-3,0,-2,0,-1", skill.CellPattern);
        }

        // The list ends at the first triple whose third field is zero, not at the end of the row.
        [TestMethod]
        public async Task ThePatternStopsAtTheFirstZeroContinuesFlag()
        {
            var skill = await ParseOneAsync(CreateSkillData(skillVNum: 2, cells: Line(3)));
            Assert.AreEqual("0,-3,0,-2,0,-1", skill.CellPattern);
        }

        // CELL holds thirty cells and no more: 2 + 30*3 + 1 = 93 fields. Ten skills need more and
        // continue in the tail of COST, which is zeros for the other 1948.
        [TestMethod]
        public async Task APatternLongerThanThirtyContinuesInTheTailOfCost()
        {
            var skill = await ParseOneAsync(CreateSkillData(skillVNum: 1857,
                cells: Line(30), tailCells: Line(4, dx: 1)));

            Assert.AreEqual(34, skill.CellPattern.NotNull().Split(',').Length / 2);
            Assert.IsTrue(skill.CellPattern.NotNull().EndsWith("1,-4,1,-3,1,-2,1,-1"),
                "the tail is appended after the thirty CELL holds");
        }

        [TestMethod]
        public async Task TheFieldAfterTheCellsCentresThemOnTheTarget()
        {
            var skill = await ParseOneAsync(CreateSkillData(skillVNum: 1620, cells: Line(3), cellsAroundTarget: true));
            Assert.IsTrue(skill.CellsAroundTarget);
        }

        [TestMethod]
        [DataRow((short)896, true)]
        [DataRow((short)244, false)]
        public async Task GrowthShieldHoldsItsPose(short vnum, bool holds) =>
            Assert.AreEqual(holds, (await ParseOneAsync(CreateSkillData(skillVNum: vnum, cells: Line(3)))).HoldsPose);

        [TestMethod]
        public async Task CellsAreAroundTheCasterByDefault()
        {
            var skill = await ParseOneAsync(CreateSkillData(skillVNum: 244, cells: Line(3)));
            Assert.IsFalse(skill.CellsAroundTarget);
        }

        [TestMethod]
        public async Task AFullCellWithAnEmptyTailStopsAtThirty()
        {
            var skill = await ParseOneAsync(CreateSkillData(skillVNum: 1175, cells: Line(30)));
            Assert.AreEqual(30, skill.CellPattern.NotNull().Split(',').Length / 2);
        }

        [TestMethod]
        public async Task SkillParser_ReadsComboTripletsAfterTheSwitch()
        {
            // Skill 220's real row: the leading 1 is the switch, the triplets follow it.
            var content = CreateSkillData(skillVNum: 220, name: "Basic Slash",
                fcombo: "1\t3\t40\t513\t4\t25\t525\t5\t13\t524\t0\t0\t0\t0\t0\t0");
            CreateTestFile(content);

            var parser = new SkillParser(_bCardDaoMock.Object, _comboDaoMock.Object,
                _skillDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.InsertSkillsAsync(_tempFolder);

            var combos = _savedCombos.Where(c => c.SkillVNum == 220).OrderBy(c => c.Hit).ToList();
            Assert.AreEqual(3, combos.Count);

            Assert.AreEqual(3, combos[0].Hit);
            Assert.AreEqual(40, combos[0].Animation);
            Assert.AreEqual(513, combos[0].Effect);

            Assert.AreEqual(4, combos[1].Hit);
            Assert.AreEqual(25, combos[1].Animation);
            Assert.AreEqual(525, combos[1].Effect);

            Assert.AreEqual(5, combos[2].Hit);
            Assert.AreEqual(13, combos[2].Animation);
            Assert.AreEqual(524, combos[2].Effect);

            Assert.IsTrue(combos.All(c => c.Hit < 10),
                "a hit number in the hundreds is a triplet read one field early");
        }

        [TestMethod]
        public async Task SkillParser_ASkillWithNoChainSavesNoSteps()
        {
            // The switch is 0 and every triplet is zero: nothing to save. Guards against the
            // switch itself being mistaken for a step.
            CreateTestFile(CreateSkillData(skillVNum: 1, name: "Fireball"));

            var parser = new SkillParser(_bCardDaoMock.Object, _comboDaoMock.Object,
                _skillDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.InsertSkillsAsync(_tempFolder);

            Assert.AreEqual(0, _savedCombos.Count);
        }

        [TestMethod]
        public async Task SkillParser_ParsesSingleSkill()
        {
            var content = CreateSkillData(skillVNum: 1, name: "Fireball", mpCost: 50, cooldown: 10);
            CreateTestFile(content);

            var parser = new SkillParser(_bCardDaoMock.Object, _comboDaoMock.Object, _skillDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.InsertSkillsAsync(_tempFolder);

            Assert.AreEqual(1, _savedSkills.Count);
            Assert.AreEqual(1, _savedSkills[0].SkillVNum);
            Assert.AreEqual("Fireball", _savedSkills[0].NameI18NKey);
            Assert.AreEqual(50, _savedSkills[0].MpCost);
            Assert.AreEqual(10, _savedSkills[0].Cooldown);
        }

        [TestMethod]
        public async Task SkillParser_ParsesMultipleSkills()
        {
            var content = CreateSkillData(skillVNum: 1, name: "Skill1") + "\n" +
                          CreateSkillData(skillVNum: 2, name: "Skill2") + "\n" +
                          CreateSkillData(skillVNum: 3, name: "Skill3");
            CreateTestFile(content);

            var parser = new SkillParser(_bCardDaoMock.Object, _comboDaoMock.Object, _skillDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.InsertSkillsAsync(_tempFolder);

            Assert.AreEqual(3, _savedSkills.Count);
        }

        [TestMethod]
        public async Task SkillParser_ParsesTargetFields()
        {
            var content = CreateSkillData(skillVNum: 1, targetType: 1, hitType: 2, range: 5, targetRange: 3);
            CreateTestFile(content);

            var parser = new SkillParser(_bCardDaoMock.Object, _comboDaoMock.Object, _skillDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.InsertSkillsAsync(_tempFolder);

            Assert.AreEqual(1, _savedSkills.Count);
            Assert.AreEqual(1, _savedSkills[0].TargetType);
            Assert.AreEqual(2, _savedSkills[0].HitType);
            Assert.AreEqual(5, _savedSkills[0].Range);
            Assert.AreEqual(3, _savedSkills[0].TargetRange);
        }

        [TestMethod]
        public async Task SkillParser_ParsesElementField()
        {
            var content = CreateSkillData(skillVNum: 1, element: 2);
            CreateTestFile(content);

            var parser = new SkillParser(_bCardDaoMock.Object, _comboDaoMock.Object, _skillDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.InsertSkillsAsync(_tempFolder);

            Assert.AreEqual(1, _savedSkills.Count);
            Assert.AreEqual(2, _savedSkills[0].Element);
        }

        [TestMethod]
        public async Task SkillParser_HandlesEmptyFile()
        {
            CreateTestFile("");

            var parser = new SkillParser(_bCardDaoMock.Object, _comboDaoMock.Object, _skillDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.InsertSkillsAsync(_tempFolder);

            Assert.AreEqual(0, _savedSkills.Count);
        }

        // Kinds 4 to 9 of the training courses, by their client tooltips: max HP, max MP, attack,
        // defence, HP recovery and MP recovery, each by the first DATA field.
        [TestMethod]
        [DataRow((short)4, BCardEffect.MaxHpmpMaximumHpIncreased)]
        [DataRow((short)5, BCardEffect.MaxHpmpMaximumMpIncreased)]
        [DataRow((short)6, BCardEffect.AttackPowerAllAttacksIncreased)]
        [DataRow((short)7, BCardEffect.DefenceAllIncreased)]
        [DataRow((short)8, BCardEffect.RecoveryHpRecoveryIncreased)]
        [DataRow((short)9, BCardEffect.RecoveryMpRecoveryIncreased)]
        public async Task ATrainingCourseCarriesWhatItRaises(short kind, BCardEffect effect)
        {
            await ParseOneAsync(CreateSkillData(skillVNum: 36, skillType: 0, castId: kind, upgradeSkill: 50));

            var card = _savedBCards.Single();
            Assert.AreEqual((short)36, card.SkillVNum);
            Assert.AreEqual(effect, card.Effect());
            Assert.AreEqual(50, card.FirstData);
        }

        // From kind 19 on, DATA c1 is the tome's tier and the amount sits in c2.
        [TestMethod]
        [DataRow((short)19, BCardEffect.LeonaPassiveSkillAttackIncreasedInPvp)]
        [DataRow((short)24, BCardEffect.MaxHpmpMaximumHpIncreased)]
        [DataRow((short)28, BCardEffect.ElementResistanceAllIncreased)]
        [DataRow((short)29, BCardEffect.ItemExpIncreased)]
        [DataRow((short)30, BCardEffect.ItemIncreaseEarnedGold)]
        [DataRow((short)39, BCardEffect.ExtraRaidBoxChance)]
        [DataRow((short)44, BCardEffect.IncreaseFairyElement)]
        [DataRow((short)46, BCardEffect.DropX2Chance)]
        public async Task ATomeRaisesItsStatByItsSecondDataField(short kind, BCardEffect effect)
        {
            await ParseOneAsync(CreateSkillData(skillVNum: 99, skillType: 0, castId: kind, upgradeSkill: 2, upgradeType: 4000));

            var card = _savedBCards.Single();
            Assert.AreEqual(effect, card.Effect());
            Assert.AreEqual(4000, card.FirstData);
        }

        [TestMethod]
        public async Task ATwoAmountTomeRaisesAttackByTheFirstAndDefenceByTheSecond()
        {
            await ParseOneAsync(CreateSkillData(skillVNum: 121, skillType: 0, castId: 37, upgradeSkill: 3, upgradeType: 100, dataThird: 75));

            var cards = _savedBCards.ToDictionary(c => c.Effect(), c => c.FirstData);
            Assert.AreEqual(2, cards.Count);
            Assert.AreEqual(100, cards[BCardEffect.AttackPowerAllAttacksIncreased]);
            Assert.AreEqual(75, cards[BCardEffect.DefenceAllIncreased]);
        }

        // An Eagle Loa Tome of 120 lists ranged attack 120, ranged defence 60, hit rate 240 and dodge 120.
        [TestMethod]
        public async Task ARangedTomeDerivesItsDefenceHitRateAndDodgeFromItsAmount()
        {
            await ParseOneAsync(CreateSkillData(skillVNum: 114, skillType: 0, castId: 32, upgradeSkill: 1, upgradeType: 120));

            var cards = _savedBCards.ToDictionary(c => c.Effect(), c => c.FirstData);
            Assert.AreEqual(120, cards[BCardEffect.AttackPowerRangedAttacksIncreased]);
            Assert.AreEqual(60, cards[BCardEffect.DefenceRangedIncreased]);
            Assert.AreEqual(240, cards[BCardEffect.TargetAllHitRateIncreased]);
            Assert.AreEqual(120, cards[BCardEffect.DodgeAndDefencePercentDodgeIncreased]);
        }

        [TestMethod]
        public async Task ACourseOfAnotherKindGetsNothing()
        {
            await ParseOneAsync(CreateSkillData(skillVNum: 20, skillType: 0, castId: 0, upgradeSkill: 3));

            Assert.AreEqual(0, _savedBCards.Count);
        }

        [TestMethod]
        public async Task AnActiveSkillWithTheSameCastIdGetsNothing()
        {
            await ParseOneAsync(CreateSkillData(skillVNum: 224, skillType: 1, castId: 4, upgradeSkill: 50));

            Assert.AreEqual(0, _savedBCards.Count);
        }
    }
}
