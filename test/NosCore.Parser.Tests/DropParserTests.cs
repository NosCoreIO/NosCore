//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Tests.Shared;
using NosCore.Database.Mapping;
using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.Database;
using NosCore.Parser.Parsers;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class DropParserTests
    {
        private Mock<IDao<DropDto, short>> _dropDaoMock;
        private List<DropDto> _savedDrops;
        private readonly List<MapDto> _maps = [new() { MapId = 22 }, new() { MapId = 181 }, new() { MapId = 191 }, new() { MapId = 195 }];
        private IDao<MapDto, short> _mapDao;

        [TestInitialize]
        public void Setup()
        {
            _dropDaoMock = DaoMock.Create<DropDto, short>();
            _savedDrops = [];
            _dropDaoMock
                .Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<DropDto>>()))
                .Callback<IEnumerable<DropDto>>(d => _savedDrops.AddRange(d))
                .ReturnsAsync(true);
            var maps = DaoMock.Create<MapDto, short>();
            maps.Setup(x => x.LoadAllAsync()).ReturnsAsync(_maps);
            _mapDao = maps.Object;
        }

        [TestMethod]
        public void GenerateDropDtoPropagatesAllFields()
        {
            var parser = new DropParser(_dropDaoMock.Object, _mapDao);

            var dto = parser.GenerateDropDto(
                vnum: 1012,
                amount: 3,
                monsterVNum: 42,
                dropChance: 1500,
                mapTypeId: MapTypeType.Act1);

            Assert.AreEqual<short>(1012, dto.VNum);
            Assert.AreEqual(3, dto.Amount);
            Assert.AreEqual((short?)42, dto.MonsterVNum);
            Assert.AreEqual(1500, dto.DropChance);
            Assert.AreEqual<MapTypeType?>(MapTypeType.Act1, dto.MapTypeId);
        }

        [TestMethod]
        public void GenerateDropDtoAcceptsNullMonsterVNumForMapWideDrops()
        {
            var parser = new DropParser(_dropDaoMock.Object, _mapDao);

            var dto = parser.GenerateDropDto(
                vnum: 2282,
                amount: 1,
                monsterVNum: null,
                dropChance: 2500,
                mapTypeId: MapTypeType.Act2);

            Assert.IsNull(dto.MonsterVNum);
            Assert.AreEqual<short>(2282, dto.VNum);
        }

        [TestMethod]
        public async Task InsertDropAsyncEmitsDropsForEveryMajorActMapType()
        {
            var parser = new DropParser(_dropDaoMock.Object, _mapDao);
            await parser.InsertDropAsync();

            foreach (var mapType in new[]
            {
                MapTypeType.Act1, MapTypeType.Act2, MapTypeType.Act3, MapTypeType.Act32,
                MapTypeType.Act4, MapTypeType.Act42, MapTypeType.Act51, MapTypeType.Act52,
                MapTypeType.Act61A, MapTypeType.Act61D, MapTypeType.Act62, MapTypeType.Oasis,
                MapTypeType.Mine1, MapTypeType.Mine2, MapTypeType.MeadowOfMine,
                MapTypeType.SunnyPlain, MapTypeType.Fernon, MapTypeType.FernonF,
                MapTypeType.Cliff, MapTypeType.CometPlain, MapTypeType.LandOfTheDead,
                MapTypeType.Act7, MapTypeType.CelestialSpire,
                MapTypeType.Act8, MapTypeType.LandOfLife, MapTypeType.Act9, MapTypeType.Act10,
            })
            {
                Assert.IsTrue(_savedDrops.Any(d => d.MapTypeId == mapType),
                    $"No drops emitted for MapType {mapType}");
            }
        }

        [TestMethod]
        public async Task InsertDropAsyncEmitsGoldDropOnEveryMajorAct()
        {
            var parser = new DropParser(_dropDaoMock.Object, _mapDao);
            await parser.InsertDropAsync();

            const short goldVNum = 1012;
            foreach (var mapType in new[]
            {
                MapTypeType.Act1, MapTypeType.Act2, MapTypeType.Act3, MapTypeType.Act4,
                MapTypeType.Act51, MapTypeType.Act52, MapTypeType.Act61A, MapTypeType.Act61D,
                MapTypeType.Act62, MapTypeType.Act7, MapTypeType.CelestialSpire, MapTypeType.Act8,
                MapTypeType.LandOfLife, MapTypeType.Act9, MapTypeType.Act10,
            })
            {
                Assert.IsTrue(_savedDrops.Any(d => d.VNum == goldVNum && d.MapTypeId == mapType),
                    $"Gold (1012) should drop on {mapType}");
            }
        }

        [TestMethod]
        [DataRow(2630, MapTypeType.Act8, DisplayName = "Dragon Gem on the Dragonveil maps")]
        [DataRow(2630, MapTypeType.LandOfLife, DisplayName = "Dragon Gem in the Land of Life")]
        [DataRow(2660, MapTypeType.LandOfLife, DisplayName = "Runic Dragon Powder")]
        [DataRow(5872, MapTypeType.Act62, DisplayName = "Tattered Diary")]
        [DataRow(5866, MapTypeType.Act62, DisplayName = "Bloodstained Testament")]
        [DataRow(2446, MapTypeType.Act62, DisplayName = "Fragment of the Fernon Tree")]
        [DataRow(5880, MapTypeType.Act61A, DisplayName = "Holy Blood")]
        [DataRow(2815, MapTypeType.Act61A, DisplayName = "Soul of Innocence")]
        [DataRow(5881, MapTypeType.Act61D, DisplayName = "Dark Energy Stone")]
        public async Task TheItemsOfAMapTypeDropThereOnce(int vnum, MapTypeType mapType)
        {
            await new DropParser(_dropDaoMock.Object, _mapDao).InsertDropAsync();

            Assert.AreEqual(1, _savedDrops.Count(d => d.VNum == vnum && d.MapTypeId == mapType));
        }

        [TestMethod]
        [DataRow(1086, MapTypeType.SunnyPlain, DisplayName = "Wild Sound Flower")]
        [DataRow(2015, MapTypeType.MeadowOfMine, DisplayName = "Snack of the first fields")]
        [DataRow(2118, MapTypeType.Act51, DisplayName = "Cooking ingredient of the desert")]
        public async Task AMapWideItemDropsOnItsFields(int vnum, MapTypeType mapType)
        {
            await new DropParser(_dropDaoMock.Object, _mapDao).InsertDropAsync();

            Assert.AreEqual(1, _savedDrops.Count(d => d.VNum == vnum && d.MapTypeId == mapType));
        }

        [TestMethod]
        public async Task NoMapRollsTheSameItemTwice()
        {
            _maps.Clear();
            _maps.AddRange(Enumerable.Range(1, 3000).Select(id => new MapDto { MapId = (short)id }));
            var mapTypes = new List<MapTypeMapDto>();
            var mapTypeDao = DaoMock.Create<MapTypeMapDto, short>();
            mapTypeDao.Setup(x => x.LoadAllAsync()).ReturnsAsync([]);
            mapTypeDao.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<MapTypeMapDto>>()))
                .Callback<IEnumerable<MapTypeMapDto>>(rows => mapTypes.AddRange(rows))
                .ReturnsAsync(true);
            await new MapTypeMapParser(mapTypeDao.Object, _mapDao).InsertMapTypeMapsAsync();
            await new DropParser(_dropDaoMock.Object, _mapDao).InsertDropAsync();

            var ofTypes = mapTypes.Join(_savedDrops, m => (MapTypeType?)m.MapTypeId, d => d.MapTypeId, (m, d) => (m.MapId, d.VNum));
            var ofMaps = _maps.Join(_savedDrops, m => (short?)m.MapId, d => d.MapId, (m, d) => (m.MapId, d.VNum));
            var twice = ofTypes.Concat(ofMaps).GroupBy(d => d).Where(g => g.Count() > 1).Select(g => g.Key).ToList();

            Assert.AreEqual(0, twice.Count, string.Join(", ", twice));
        }

        [TestMethod]
        [DataRow(22, new[] { 1238, 1240 }, DisplayName = "Recipes of the first Act 2 maps")]
        [DataRow(181, new[] { 4038, 4043 }, DisplayName = "Gloves and boots of the desert")]
        [DataRow(191, new[] { 2357, 2360, 2367, 2368, 2369, 4039, 4044 }, DisplayName = "Crystals, stones and leather of the courtyard")]
        [DataRow(195, new[] { 2359, 4039, 4044 }, DisplayName = "Crystal and leather of the temple")]
        public async Task ItemsOfASingleMapDropOnlyThere(int mapId, int[] vNums)
        {
            await new DropParser(_dropDaoMock.Object, _mapDao).InsertDropAsync();

            CollectionAssert.AreEquivalent(vNums, _savedDrops.Where(d => d.MapId == mapId).Select(d => (int)d.VNum).ToList());
        }

        [TestMethod]
        public async Task ItemsOfAMapThatIsNotStoredAreLeftOut()
        {
            _maps.Clear();

            await new DropParser(_dropDaoMock.Object, _mapDao).InsertDropAsync();

            Assert.IsFalse(_savedDrops.Any(d => d.MapId != null));
        }

        [TestMethod]
        [DataRow(MapTypeType.Act2)]
        [DataRow(MapTypeType.Oasis)]
        public async Task RaidSealsDropInActTwoAndTheOasis(MapTypeType mapType)
        {
            await new DropParser(_dropDaoMock.Object, _mapDao).InsertDropAsync();

            CollectionAssert.AreEquivalent(new[] { 5853, 5854, 5855 },
                _savedDrops.Where(d => d.MapTypeId == mapType && d.VNum is >= 5853 and <= 5855).Select(d => (int)d.VNum).ToList());
        }

        [TestMethod]
        public async Task ParsingTwiceKeepsOneCopyOfEachGeneralDropAndTheMonsterDrops()
        {
            var options = new DbContextOptionsBuilder<NosCoreContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            var dropDao = new Dao<Database.Entities.Drop, DropDto, short>(NullLogger<Dao<Database.Entities.Drop, DropDto, short>>.Instance, TestLocalizers.DaoLog, () => new NosCoreContext(options), EntityMapper.Instance);
            var parser = new DropParser(dropDao, _mapDao);
            await dropDao.TryInsertOrUpdateAsync(parser.GenerateDropDto(1012, 1, 24, 5000, 0)).OrThrowAsync();

            await parser.InsertDropAsync();
            var generalDrops = dropDao.LoadAll().Count(s => s.MonsterVNum == null);
            await parser.InsertDropAsync();

            Assert.IsTrue(generalDrops > 0);
            Assert.AreEqual(generalDrops, dropDao.LoadAll().Count(s => s.MonsterVNum == null));
            Assert.AreEqual(1, dropDao.LoadAll().Count(s => s.MonsterVNum == 24));
        }

        [TestMethod]
        public async Task ARerunKeepsTheGeneralDropRowsAndPutsBackAChangedChance()
        {
            var options = new DbContextOptionsBuilder<NosCoreContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            var dropDao = new Dao<Database.Entities.Drop, DropDto, short>(NullLogger<Dao<Database.Entities.Drop, DropDto, short>>.Instance, TestLocalizers.DaoLog, () => new NosCoreContext(options), EntityMapper.Instance);
            var parser = new DropParser(dropDao, _mapDao);
            await parser.InsertDropAsync();
            var ids = dropDao.LoadAll().Select(s => s.DropId).OrderBy(s => s).ToList();
            var gold = dropDao.LoadAll().First(s => s.VNum == 1012 && s.MapTypeId == MapTypeType.Act1);
            gold.DropChance = 1;
            await dropDao.TryInsertOrUpdateAsync(gold).OrThrowAsync();
            await dropDao.TryInsertOrUpdateAsync(parser.GenerateDropDto(2359, 1, null, 100000, MapTypeType.Act1)).OrThrowAsync();

            await parser.InsertDropAsync();

            CollectionAssert.AreEqual(ids, dropDao.LoadAll().Select(s => s.DropId).OrderBy(s => s).ToList());
            Assert.AreEqual(12000, dropDao.LoadAll().Single(s => s.DropId == gold.DropId).DropChance);
        }
    }
}
