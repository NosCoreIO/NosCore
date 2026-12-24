//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Parser.Parsers;
using NosCore.Tests.Shared;
using NosCore.Shared.I18N;
using System.Collections.Generic;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class MapParserTests
    {
        private Mock<IDao<MapDto, short>> _daoMock;
        private Mock<ILogLanguageLocalizer<LogLanguageKey>> _logLanguageMock;
        private readonly TempFolder _tempFolder = new();

        [TestInitialize]
        public void Setup()
        {
            _logLanguageMock = new Mock<ILogLanguageLocalizer<LogLanguageKey>>();
            _daoMock = DaoMock.Create<MapDto, short>();
        }

        [TestCleanup]
        public void Cleanup() => _tempFolder.Dispose();

        private void WriteMapIdDat(string content) =>
            File.WriteAllText(Path.Combine(_tempFolder, "MapIDData.dat"), content);

        [TestMethod]
        public async Task MapParser_MarksTheArenasAndWhereSignpostsGo()
        {
            WriteMapIdDat("");
            var maps = Path.Combine(_tempFolder, "map");
            Directory.CreateDirectory(maps);
            foreach (var mapId in new[] { "1", "2006", "2106" })
            {
                File.WriteAllBytes(Path.Combine(maps, mapId), new byte[] { 1, 0, 1, 0, 0 });
            }

            List<MapDto> saved = [];
            _daoMock.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<MapDto>>()))
                .Callback<IEnumerable<MapDto>>(m => saved.AddRange(m))
                .ReturnsAsync(true);
            var parser = new MapParser(_daoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.InsertOrUpdateMapsAsync(_tempFolder, new List<IPacket>());

            Assert.AreEqual(ArenaType.None, saved.Single(m => m.MapId == 1).Arena);
            Assert.IsTrue(saved.Single(m => m.MapId == 1).AllowsSignposts);
            Assert.IsFalse(saved.Single(m => m.MapId == 2006).AllowsSignposts);
            Assert.AreEqual(ArenaType.Individual, saved.Single(m => m.MapId == 2006).Arena);
            Assert.AreEqual(ArenaType.Family, saved.Single(m => m.MapId == 2106).Arena);
        }

        [TestMethod]
        public async Task MapParser_TakesTheMapTypeFromTheTrace()
        {
            WriteMapIdDat("");
            var maps = Path.Combine(_tempFolder, "map");
            Directory.CreateDirectory(maps);
            foreach (var mapId in new[] { "1", "4101", "20001", "2550", "2551" })
            {
                File.WriteAllBytes(Path.Combine(maps, mapId), new byte[] { 1, 0, 1, 0, 0 });
            }

            List<MapDto> saved = [];
            _daoMock.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<MapDto>>()))
                .Callback<IEnumerable<MapDto>>(m => saved.AddRange(m))
                .ReturnsAsync(true);
            var parser = new MapParser(_daoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.InsertOrUpdateMapsAsync(_tempFolder, new List<IPacket>
            {
                new AtPacket { MapId = 1, Music = 3, MapType = MapType.Normal },
                new AtPacket { MapId = 4101, Music = 50, MapType = MapType.TimeSpace },
                new AtPacket { MapId = 20001, Music = 80, MapType = MapType.Miniland },
                new AtPacket { MapId = 2551, Music = 12, MapType = MapType.TimeSpace },
                new AtPacket { MapId = 2551, Music = 12, MapType = MapType.Normal },
            });

            Assert.AreEqual(MapType.Normal, saved.Single(m => m.MapId == 1).MapType);
            Assert.AreEqual(MapType.Normal, saved.Single(m => m.MapId == 4101).MapType);
            Assert.AreEqual(50, saved.Single(m => m.MapId == 4101).Music);
            Assert.AreEqual(MapType.Normal, saved.Single(m => m.MapId == 2551).MapType);
            Assert.AreEqual(MapType.Miniland, saved.Single(m => m.MapId == 20001).MapType);
            Assert.AreEqual(80, saved.Single(m => m.MapId == 20001).Music);
            Assert.AreEqual(MapType.Normal, saved.Single(m => m.MapId == 2550).MapType);
        }

        [TestMethod]
        public async Task MapParser_GivesAMapShownOnAnotherGridItsOwnRow()
        {
            WriteMapIdDat("");
            var maps = Path.Combine(_tempFolder, "map");
            Directory.CreateDirectory(maps);
            var grid = new byte[] { 2, 0, 1, 0, 0, 1 };
            File.WriteAllBytes(Path.Combine(maps, "2107"), grid);
            File.WriteAllBytes(Path.Combine(maps, "46"), new byte[] { 1, 0, 1, 0, 0 });

            List<MapDto> saved = [];
            _daoMock.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<MapDto>>()))
                .Callback<IEnumerable<MapDto>>(m => saved.AddRange(m))
                .ReturnsAsync(true);
            var parser = new MapParser(_daoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            // The Pyjama room is shown as its grid, the Grey Soulstone's room as 2112.
            await parser.InsertOrUpdateMapsAsync(_tempFolder, new List<IPacket>
            {
                new AtPacket { MapId = 46, Music = 26, MapType = MapType.Normal },
                new CMapPacket { Id = 46, IsEntering = true },
                new AtPacket { MapId = 2107, Music = 14, MapType = MapType.Normal },
                new CMapPacket { Id = 2112, IsEntering = true },
                new AtPacket { MapId = 2107, Music = 14, MapType = MapType.Normal },
                new CMapPacket { Id = 2107, IsEntering = true },
            });

            var room = saved.Single(m => m.MapId == 2112);
            Assert.AreEqual((short)2107, room.GridMapId);
            CollectionAssert.AreEqual(grid, room.Data);
            Assert.AreEqual(14, room.Music);
            Assert.IsNull(saved.Single(m => m.MapId == 2107).GridMapId);
            Assert.IsNull(saved.Single(m => m.MapId == 46).GridMapId);
            Assert.AreEqual(3, saved.Count);
        }

        [TestMethod]
        public async Task MapParser_GivesAMapWithAFileTheGridItIsOnlyEverShownOn()
        {
            WriteMapIdDat("");
            var maps = Path.Combine(_tempFolder, "map");
            Directory.CreateDirectory(maps);
            var grid = new byte[] { 2, 0, 1, 0, 0, 0 };
            File.WriteAllBytes(Path.Combine(maps, "2527"), grid);
            File.WriteAllBytes(Path.Combine(maps, "248"), new byte[] { 2, 0, 1, 0, 1, 1 });
            File.WriteAllBytes(Path.Combine(maps, "20"), new byte[] { 1, 0, 1, 0, 0 });
            File.WriteAllBytes(Path.Combine(maps, "88"), new byte[] { 1, 0, 1, 0, 1 });

            List<MapDto> saved = [];
            _daoMock.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<MapDto>>()))
                .Callback<IEnumerable<MapDto>>(m => saved.AddRange(m))
                .ReturnsAsync(true);
            var parser = new MapParser(_daoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.InsertOrUpdateMapsAsync(_tempFolder, new List<IPacket>
            {
                new AtPacket { MapId = 2527, Music = 3, MapType = MapType.Normal },
                new CMapPacket { Id = 248, IsEntering = true },
                new AtPacket { MapId = 88, Music = 5, MapType = MapType.Normal },
                new CMapPacket { Id = 20, IsEntering = true },
                new AtPacket { MapId = 20, Music = 6, MapType = MapType.Normal },
                new CMapPacket { Id = 20, IsEntering = true },
            });

            var airship = saved.Single(m => m.MapId == 248);
            Assert.AreEqual((short)2527, airship.GridMapId);
            CollectionAssert.AreEqual(grid, airship.Data);
            Assert.AreEqual(3, airship.Music);
            Assert.IsNull(saved.Single(m => m.MapId == 20).GridMapId, "a map also entered on its own grid keeps it");
            Assert.AreEqual(4, saved.Count);
        }

        [TestMethod]
        public async Task MapParser_TakesAGridFromItsFileEvenWhenThatMapIsShownElsewhere()
        {
            WriteMapIdDat("");
            var maps = Path.Combine(_tempFolder, "map");
            Directory.CreateDirectory(maps);
            var second = new byte[] { 1, 0, 1, 0, 0 };
            File.WriteAllBytes(Path.Combine(maps, "2"), second);
            File.WriteAllBytes(Path.Combine(maps, "3"), new byte[] { 1, 0, 1, 0, 1 });

            List<MapDto> saved = [];
            _daoMock.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<MapDto>>()))
                .Callback<IEnumerable<MapDto>>(m => saved.AddRange(m))
                .ReturnsAsync(true);
            var parser = new MapParser(_daoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.InsertOrUpdateMapsAsync(_tempFolder, new List<IPacket>
            {
                new AtPacket { MapId = 3, MapType = MapType.Normal },
                new CMapPacket { Id = 2, IsEntering = true },
                new AtPacket { MapId = 2, MapType = MapType.Normal },
                new CMapPacket { Id = 1, IsEntering = true },
            });

            var shown = saved.Single(m => m.MapId == 1);
            Assert.AreEqual((short)2, shown.GridMapId);
            CollectionAssert.AreEqual(second, shown.Data);
        }

        [TestMethod]
        public async Task MapParser_AddsDragonCavernPathOnKertosCaveGridWithoutATrace()
        {
            WriteMapIdDat("2567 2567 1 -1 zts230e");
            var maps = Path.Combine(_tempFolder, "map");
            Directory.CreateDirectory(maps);
            var grid = new byte[] { 2, 0, 1, 0, 0, 1 };
            File.WriteAllBytes(Path.Combine(maps, "2553"), grid);

            List<MapDto> saved = [];
            _daoMock.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<MapDto>>()))
                .Callback<IEnumerable<MapDto>>(m => saved.AddRange(m))
                .ReturnsAsync(true);
            var parser = new MapParser(_daoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.InsertOrUpdateMapsAsync(_tempFolder, new List<IPacket>());

            var path = saved.Single(m => m.MapId == 2567);
            Assert.AreEqual((short)2553, path.GridMapId);
            CollectionAssert.AreEqual(grid, path.Data);
            Assert.AreEqual(66, path.Music);
            Assert.AreEqual("zts230e", path.NameI18NKey);
        }


        [TestMethod]
        public async Task MapParser_ParsesSingleEntry()
        {
            WriteMapIdDat("1 1 0 0 nosvillage\r\nDATA 0\r\n");
            var parser = new MapParser(_daoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            var result = await parser.ParseDatAsync(_tempFolder);

            Assert.AreEqual(1, result.Count);
            Assert.AreEqual(1, result[0].MapId);
            Assert.AreEqual("nosvillage", result[0].NameI18NKey);
        }

        [TestMethod]
        public async Task MapParser_ParsesMultipleEntries()
        {
            WriteMapIdDat(
                "1 1 0 0 nosvillage\r\nDATA 0\r\n" +
                "2 2 0 0 alveus\r\nDATA 0\r\n" +
                "145 145 0 0 oldnosville\r\nDATA 0\r\n");
            var parser = new MapParser(_daoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            var result = await parser.ParseDatAsync(_tempFolder);

            Assert.AreEqual(3, result.Count);
            Assert.IsTrue(result.Any(m => m.MapId == 1 && m.NameI18NKey == "nosvillage"));
            Assert.IsTrue(result.Any(m => m.MapId == 2 && m.NameI18NKey == "alveus"));
            Assert.IsTrue(result.Any(m => m.MapId == 145 && m.NameI18NKey == "oldnosville"));
        }

        [TestMethod]
        public async Task MapParser_KeepsAnEntryFollowedByANonZeroRegion()
        {
            WriteMapIdDat(
                "170 170 2 3 desert\rDATA 1\r\r" +
                "171 171 2 4 portsurroundings\rDATA 1\r\r" +
                "172 172 2 5 neilscamp\rDATA 0\r");
            var parser = new MapParser(_daoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            var result = await parser.ParseDatAsync(_tempFolder);

            Assert.AreEqual(3, result.Count);
            Assert.IsTrue(result.Any(m => m.MapId == 171 && m.NameI18NKey == "portsurroundings"));
        }

        [TestMethod]
        public async Task MapParser_NamesEveryMapOfARange()
        {
            WriteMapIdDat("# startMapId endMapId\r4000 4002 1 -1 arena\rDATA 0\r");
            var parser = new MapParser(_daoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            var result = await parser.ParseDatAsync(_tempFolder);

            CollectionAssert.AreEquivalent(new short[] { 4000, 4001, 4002 }, result.Select(m => m.MapId).ToArray());
            Assert.IsTrue(result.All(m => m.NameI18NKey == "arena"));
        }

        [TestMethod]
        public async Task MapParser_KeepsTheFirstLineForARepeatedMap()
        {
            WriteMapIdDat("2592 2592 1 -1 first\rDATA 0\r2592 2592 1 -1 second\rDATA 0\r");
            var parser = new MapParser(_daoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            var result = await parser.ParseDatAsync(_tempFolder);

            Assert.AreEqual(1, result.Count);
            Assert.AreEqual("first", result[0].NameI18NKey);
        }

        [TestMethod]
        public async Task MapParser_EmptyFileReturnsEmptyList()
        {
            WriteMapIdDat("");
            var parser = new MapParser(_daoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            var result = await parser.ParseDatAsync(_tempFolder);

            Assert.AreEqual(0, result.Count);
        }

        [TestMethod]
        [DataRow((short)1, (byte)0, null)]
        [DataRow((short)264, (byte)0, null)]
        [DataRow((short)265, (byte)60, null)]
        [DataRow((short)283, (byte)60, null)]
        [DataRow((short)293, (byte)80, null)]
        [DataRow((short)2628, (byte)10, null)]
        [DataRow((short)2700, (byte)0, null)]
        [DataRow((short)2750, (byte)30, (byte)64)]
        [DataRow((short)2751, (byte)60, (byte)82)]
        [DataRow((short)2758, (byte)80, (byte)90)]
        public async Task EveryMapIsStoredWithTheChampionLevelsItLetsIn(short mapId, byte minimum, byte? maximum)
        {
            WriteMapIdDat("");
            var maps = Path.Combine(_tempFolder, "map");
            Directory.CreateDirectory(maps);
            File.WriteAllBytes(Path.Combine(maps, mapId.ToString()), [2, 0, 1, 0, 0, 1]);
            List<MapDto> saved = [];
            _daoMock.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<MapDto>>()))
                .Callback<IEnumerable<MapDto>>(m => saved.AddRange(m))
                .ReturnsAsync(true);

            await new MapParser(_daoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object)
                .InsertOrUpdateMapsAsync(_tempFolder, new List<IPacket>());

            var map = saved.Single(m => m.MapId == mapId);
            Assert.AreEqual(minimum, map.MinimumHeroLevel);
            Assert.AreEqual(maximum, map.MaximumHeroLevel);
        }
    }
}
