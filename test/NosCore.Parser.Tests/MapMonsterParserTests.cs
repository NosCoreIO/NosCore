//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Database;
using NosCore.Database.Entities;
using NosCore.Database.Mapping;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Interfaces;
using NosCore.Parser.Parsers;
using NosCore.Tests.Shared;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class MapMonsterParserTests
    {
        private Mock<ILogger<MapMonsterParser>> _loggerMock;
        private Mock<ILogLanguageLocalizer<LogLanguageKey>> _logLanguageMock;
        private Mock<IDao<MapMonsterDto, int>> _mapMonsterDaoMock;
        private Mock<IDao<NpcMonsterDto, short>> _npcMonsterDaoMock;
        private List<MapMonsterDto> _savedMonsters;

        [TestInitialize]
        public void Setup()
        {
            _loggerMock = new Mock<ILogger<MapMonsterParser>>();
            _logLanguageMock = new Mock<ILogLanguageLocalizer<LogLanguageKey>>();
            _mapMonsterDaoMock = DaoMock.Create<MapMonsterDto, int>();
            _npcMonsterDaoMock = DaoMock.Create<NpcMonsterDto, short>();
            _savedMonsters = [];

            _mapMonsterDaoMock
                .Setup(x => x.LoadAllAsync())
                .ReturnsAsync(new List<MapMonsterDto>());

            _mapMonsterDaoMock
                .Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<MapMonsterDto>>()))
                .Callback<IEnumerable<MapMonsterDto>>(monsters => _savedMonsters.AddRange(monsters))
                .ReturnsAsync(true);

            _npcMonsterDaoMock
                .Setup(x => x.LoadAllAsync())
                .ReturnsAsync(new List<NpcMonsterDto>
                {
                    new() { NpcMonsterVNum = 1, CanWalk = true },
                    new() { NpcMonsterVNum = 2, CanWalk = true },
                    new() { NpcMonsterVNum = 100, CanWalk = true }
                });
        }

        [TestMethod]
        public async Task MapMonsterParser_ParsesSingleMonster()
        {
            var packets = new List<IPacket>
            {
                Captured.Arrival(1),
                Captured.Monster(1, 1001, 100, 100, 2)
            };

            var parser = new MapMonsterParser(_mapMonsterDaoMock.Object, _npcMonsterDaoMock.Object, _loggerMock.Object, _logLanguageMock.Object);
            await parser.InsertMapMonsterAsync(packets);

            Assert.AreEqual(1, _savedMonsters.Count);
            Assert.AreEqual(1, _savedMonsters[0].MapId);
            Assert.AreEqual(1, _savedMonsters[0].VNum);
            Assert.AreEqual(1001, _savedMonsters[0].MapMonsterId);
            Assert.AreEqual(100, _savedMonsters[0].MapX);
            Assert.AreEqual(100, _savedMonsters[0].MapY);
        }

        [TestMethod]
        public async Task AMonsterKeepsTheTalkItIsShownWith()
        {
            var packets = new List<IPacket>
            {
                Captured.Arrival(5),
                Captured.Monster(1, 1001, 102, 154, dialog: 99),
                Captured.Monster(2, 1002, 110, 110)
            };

            var parser = new MapMonsterParser(_mapMonsterDaoMock.Object, _npcMonsterDaoMock.Object, _loggerMock.Object, _logLanguageMock.Object);
            await parser.InsertMapMonsterAsync(packets);

            Assert.AreEqual((short?)99, _savedMonsters.Single(m => m.MapMonsterId == 1001).Dialog);
            Assert.IsNull(_savedMonsters.Single(m => m.MapMonsterId == 1002).Dialog);
        }

        [TestMethod]
        public async Task MapMonsterParser_ParsesMultipleMonsters()
        {
            var packets = new List<IPacket>
            {
                Captured.Arrival(1),
                Captured.Monster(1, 1001, 100, 100, 2),
                Captured.Monster(2, 1002, 110, 110, 3)
            };

            var parser = new MapMonsterParser(_mapMonsterDaoMock.Object, _npcMonsterDaoMock.Object, _loggerMock.Object, _logLanguageMock.Object);
            await parser.InsertMapMonsterAsync(packets);

            Assert.AreEqual(2, _savedMonsters.Count);
        }

        [TestMethod]
        public async Task MapMonsterParser_SkipsDuplicateMapMonsterId()
        {
            var packets = new List<IPacket>
            {
                Captured.Arrival(1),
                Captured.Monster(1, 1001, 100, 100, 2),
                Captured.Monster(1, 1001, 110, 110, 3)
            };

            var parser = new MapMonsterParser(_mapMonsterDaoMock.Object, _npcMonsterDaoMock.Object, _loggerMock.Object, _logLanguageMock.Object);
            await parser.InsertMapMonsterAsync(packets);

            Assert.AreEqual(1, _savedMonsters.Count);
        }

        [TestMethod]
        public async Task MapMonsterParser_SkipsUnknownMonsterVNum()
        {
            var packets = new List<IPacket>
            {
                Captured.Arrival(1),
                Captured.Monster(999, 1001, 100, 100, 2)
            };

            var parser = new MapMonsterParser(_mapMonsterDaoMock.Object, _npcMonsterDaoMock.Object, _loggerMock.Object, _logLanguageMock.Object);
            await parser.InsertMapMonsterAsync(packets);

            Assert.AreEqual(0, _savedMonsters.Count);
        }

        [TestMethod]
        public async Task MapMonsterParser_RemovesAMonsterTheCaptureNoLongerShows()
        {
            var monsters = InMemoryMonsters();
            await monsters.TryInsertOrUpdateAsync(new[]
            {
                new MapMonsterDto { MapMonsterId = 1001, MapId = 1, VNum = 1, MapX = 100, MapY = 100 },
                new MapMonsterDto { MapMonsterId = 1500, MapId = 1, VNum = 1, MapX = 104, MapY = 101 },
            }).OrThrowAsync();

            await new MapMonsterParser(monsters, _npcMonsterDaoMock.Object, _loggerMock.Object, _logLanguageMock.Object)
                .InsertMapMonsterAsync([Captured.Arrival(1), Captured.Monster(1, 1001, 100, 100, 2)]);

            CollectionAssert.AreEqual(new[] { 1001 }, monsters.LoadAll().Select(s => s.MapMonsterId).ToArray());
        }

        [TestMethod]
        public async Task MapMonsterParser_WithoutACaptureTheStoredMonstersStay()
        {
            var monsters = InMemoryMonsters();
            await monsters.TryInsertOrUpdateAsync(new[] { new MapMonsterDto { MapMonsterId = 1001, MapId = 1, VNum = 1, MapX = 100, MapY = 100 } }).OrThrowAsync();

            await new MapMonsterParser(monsters, _npcMonsterDaoMock.Object, _loggerMock.Object, _logLanguageMock.Object).InsertMapMonsterAsync([]);

            Assert.AreEqual(1, monsters.LoadAll().Count());
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task AMonsterNoTraceShowsStandsOnItsKnownCells(bool shownByTheTrace)
        {
            const short gryphon = 3165;
            var known = MapSpawns.All.First(spawn => spawn.VNum == gryphon && !spawn.IsNpc);
            _npcMonsterDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<NpcMonsterDto> { new() { NpcMonsterVNum = gryphon } });

            await new MapMonsterParser(_mapMonsterDaoMock.Object, _npcMonsterDaoMock.Object, _loggerMock.Object, _logLanguageMock.Object)
                .InsertMapMonsterAsync(shownByTheTrace ? [Captured.Arrival(known.MapId), Captured.Monster(gryphon, 1001, 1, 1, 2)] : []);

            var cells = _savedMonsters.Where(monster => monster.MapId == known.MapId).Select(monster => (monster.MapX, monster.MapY)).ToList();
            CollectionAssert.AreEquivalent(shownByTheTrace ? new List<(short, short)> { (1, 1) } : known.Cells.ToList(), cells);
            Assert.AreEqual(_savedMonsters.Count, _savedMonsters.Select(monster => monster.MapMonsterId).Distinct().Count());
        }

        private static IDao<MapMonsterDto, int> InMemoryMonsters()
        {
            var options = new DbContextOptionsBuilder<NosCoreContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            return new Dao<MapMonster, MapMonsterDto, int>(NullLogger<Dao<MapMonster, MapMonsterDto, int>>.Instance, TestLocalizers.DaoLog,
                () => new NosCoreContext(options), (IDaoMapper<MapMonster, MapMonsterDto>)(object)EntityMapper.Instance);
        }

        [TestMethod]
        public async Task MapMonsterParser_HandlesEmptyPacketList()
        {
            var packets = new List<IPacket>();

            var parser = new MapMonsterParser(_mapMonsterDaoMock.Object, _npcMonsterDaoMock.Object, _loggerMock.Object, _logLanguageMock.Object);
            await parser.InsertMapMonsterAsync(packets);

            Assert.AreEqual(0, _savedMonsters.Count);
        }
    }
}
