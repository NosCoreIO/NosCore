//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Parser.Parsers;
using NosCore.Tests.Shared;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class PortalParserTests
    {
        private Mock<ILogger<PortalParser>> _loggerMock;
        private Mock<ILogLanguageLocalizer<LogLanguageKey>> _logLanguageMock;
        private Mock<IDao<PortalDto, int>> _portalDaoMock;
        private Mock<IDao<MapDto, short>> _mapDaoMock;
        private List<PortalDto> _savedPortals;

        [TestInitialize]
        public void Setup()
        {
            _loggerMock = new Mock<ILogger<PortalParser>>();
            _logLanguageMock = new Mock<ILogLanguageLocalizer<LogLanguageKey>>();
            _portalDaoMock = DaoMock.Create<PortalDto, int>();
            _mapDaoMock = DaoMock.Create<MapDto, short>();
            _savedPortals = [];

            _portalDaoMock
                .Setup(x => x.LoadAllAsync())
                .ReturnsAsync(new List<PortalDto>());

            _portalDaoMock
                .Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<PortalDto>()))
                .Callback<PortalDto>(portal => _savedPortals.Add(portal))
                .ReturnsAsync((PortalDto p) => p);

            _portalDaoMock
                .Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<PortalDto>>()))
                .Callback<IEnumerable<PortalDto>>(portals => _savedPortals.AddRange(portals))
                .ReturnsAsync(true);

            _mapDaoMock
                .Setup(x => x.LoadAllAsync())
                .ReturnsAsync(new List<MapDto>
                {
                    new() { MapId = 1 },
                    new() { MapId = 2 },
                    new() { MapId = 3 },
                    new() { MapId = 150 },
                    new() { MapId = 98 },
                    new() { MapId = 20001 },
                    new() { MapId = 2586 },
                    new() { MapId = 145 },
                    new() { MapId = 2587 },
                    new() { MapId = 189 },
                    new() { MapId = 2006 },
                    new() { MapId = 2106 },
                    new() { MapId = 4 },
                    new() { MapId = 21 },
                    new() { MapId = 2104 },
                    new() { MapId = 2107 },
                    new() { MapId = 2112, GridMapId = 2107 },
                    new() { MapId = 46 }
                });
        }

        [TestMethod]
        public async Task PortalParser_ParsesPortalsBetweenMaps()
        {
            var packets = new List<IPacket>
            {
                Captured.Arrival(1),
                Captured.Portal(100, 100, 2, PortalType.TsNormal),
                Captured.Arrival(2),
                Captured.Portal(100, 100, 1, PortalType.TsNormal)
            };

            var parser = new PortalParser(_loggerMock.Object, _mapDaoMock.Object, _portalDaoMock.Object, _logLanguageMock.Object);
            await parser.InsertPortalsAsync(packets);

            var portalCount = _savedPortals.Count(p => p.SourceMapId == 1 || p.SourceMapId == 2);
            Assert.IsTrue(portalCount >= 2);
        }

        [TestMethod]
        public async Task APortalToItsOwnMapIsNotStored()
        {
            var packets = new List<IPacket>
            {
                Captured.Arrival(3),
                Captured.Portal(87, 6, 3, PortalType.MapPortal),
                Captured.Portal(104, 87, 3, PortalType.MapPortal),
            };

            var parser = new PortalParser(_loggerMock.Object, _mapDaoMock.Object, _portalDaoMock.Object, _logLanguageMock.Object);
            await parser.InsertPortalsAsync(packets);

            Assert.IsFalse(_savedPortals.Any(p => p.SourceMapId == 3));
        }

        [TestMethod]
        public async Task TheWayUpToTheWolvesCaveComesOutOnItsLedge()
        {
            var parser = new PortalParser(_loggerMock.Object, _mapDaoMock.Object, _portalDaoMock.Object, _logLanguageMock.Object);
            await parser.InsertPortalsAsync(new List<IPacket>
            {
                Captured.Arrival(21),
                Captured.Portal(96, 150, 21, PortalType.MapPortal),
            });

            var wayUp = _savedPortals.Single(p => p.SourceMapId == 21);
            Assert.AreEqual((96, 150, 21, 77, 153),
                (wayUp.SourceX, wayUp.SourceY, wayUp.DestinationMapId, wayUp.DestinationX, wayUp.DestinationY));
        }

        [TestMethod]
        public async Task AStoredPortalToItsOwnMapIsDeleted()
        {
            List<int> deleted = [];
            _portalDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<PortalDto>
            {
                new() { PortalId = 41, SourceMapId = 3, SourceX = 87, SourceY = 6, DestinationMapId = 3, DestinationX = 104, DestinationY = 87 },
            });
            _portalDaoMock.Setup(x => x.TryDeleteAsync(It.IsAny<IEnumerable<int>>()))
                .Callback<IEnumerable<int>>(ids => deleted.AddRange(ids))
                .ReturnsAsync(new List<PortalDto>());

            var parser = new PortalParser(_loggerMock.Object, _mapDaoMock.Object, _portalDaoMock.Object, _logLanguageMock.Object);
            await parser.InsertPortalsAsync(new List<IPacket>());

            CollectionAssert.AreEqual(new List<int> { 41 }, deleted);
        }

        [TestMethod]
        public async Task PortalParser_CreatesHardcodedPortals()
        {
            var packets = new List<IPacket>();

            var parser = new PortalParser(_loggerMock.Object, _mapDaoMock.Object, _portalDaoMock.Object, _logLanguageMock.Object);
            await parser.InsertPortalsAsync(packets);

            Assert.IsTrue(_savedPortals.Any(p => p.SourceMapId == 150));
            Assert.IsTrue(_savedPortals.Any(p => p.SourceMapId == 20001));
            Assert.IsTrue(_savedPortals.Any(p => p.SourceMapId == 2586));
            Assert.IsTrue(_savedPortals.Any(p => p.SourceMapId == 2587));
        }

        [TestMethod]
        public async Task PortalParser_JoinsDragonCavernPathToVolcanoGate()
        {
            _mapDaoMock.Setup(x => x.LoadAllAsync())
                .ReturnsAsync(new List<MapDto> { new() { MapId = 179 }, new() { MapId = 2567, GridMapId = 2553 } });

            var parser = new PortalParser(_loggerMock.Object, _mapDaoMock.Object, _portalDaoMock.Object, _logLanguageMock.Object);
            await parser.InsertPortalsAsync(new List<IPacket>());

            var way = _savedPortals.Single(p => p.SourceMapId == 179);
            Assert.AreEqual(((short)153, (short)100, (short)2567, (short)16, (short)37),
                (way.SourceX, way.SourceY, way.DestinationMapId, way.DestinationX, way.DestinationY));
            var back = _savedPortals.Single(p => p.SourceMapId == 2567);
            Assert.AreEqual(((short)16, (short)37, (short)179, (short)153, (short)100),
                (back.SourceX, back.SourceY, back.DestinationMapId, back.DestinationX, back.DestinationY));
        }

        private async Task ParseAsync(params IPacket[] packets) =>
            await new PortalParser(_loggerMock.Object, _mapDaoMock.Object, _portalDaoMock.Object, _logLanguageMock.Object).InsertPortalsAsync(packets);

        private List<(short X, short Y, short ToX, short ToY)> Ways(short from, short to) =>
            _savedPortals.Where(p => p.SourceMapId == from && p.DestinationMapId == to)
                .Select(p => (p.SourceX, p.SourceY, p.DestinationX, p.DestinationY)).ToList();

        [TestMethod]
        public async Task ASecondCopyOfAStoredPortalIsDeleted()
        {
            List<int> deleted = [];
            _portalDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<PortalDto>
            {
                new() { PortalId = 7, SourceMapId = 1, SourceX = 10, SourceY = 20, DestinationMapId = 2, DestinationX = 30, DestinationY = 40, Type = PortalType.MapPortal },
                new() { PortalId = 8, SourceMapId = 1, SourceX = 10, SourceY = 20, DestinationMapId = 2, DestinationX = 30, DestinationY = 40, Type = PortalType.MapPortal },
            });
            _portalDaoMock.Setup(x => x.TryDeleteAsync(It.IsAny<IEnumerable<int>>()))
                .Callback<IEnumerable<int>>(ids => deleted.AddRange(ids))
                .ReturnsAsync(new List<PortalDto>());

            await ParseAsync(Captured.Arrival(1), Captured.Portal(10, 20, 2, PortalType.MapPortal),
                Captured.Arrival(2), Captured.Portal(30, 40, 1, PortalType.MapPortal));

            CollectionAssert.AreEqual(new List<int> { 8 }, deleted);
        }

        [TestMethod]
        public async Task PortalsTheTraceDoesNotShowAreRemoved()
        {
            var deleted = new List<int>();
            _mapDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<MapDto> { new() { MapId = 269 }, new() { MapId = 280 }, new() { MapId = 2700 }, new() { MapId = 2701 } });
            _portalDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<PortalDto>
            {
                new() { PortalId = 7, SourceMapId = 280, SourceX = 11, SourceY = 88, DestinationMapId = 269, DestinationX = 72, DestinationY = 22 },
                new() { PortalId = 8, SourceMapId = 2700, SourceX = 145, SourceY = 37, DestinationMapId = 2701, DestinationX = 8, DestinationY = 61 },
            });
            _portalDaoMock.Setup(x => x.TryDeleteAsync(It.IsAny<IEnumerable<int>>()))
                .Callback<IEnumerable<int>>(ids => deleted.AddRange(ids))
                .ReturnsAsync(new List<PortalDto>());

            await ParseAsync(Captured.Arrival(2700), Captured.Portal(145, 37, 2701, PortalType.MapPortal),
                Captured.Arrival(2701), Captured.Portal(8, 61, 2700, PortalType.MapPortal));

            CollectionAssert.AreEqual(new List<int> { 7 }, deleted);
            CollectionAssert.AreEquivalent(new List<(short, short, short, short)>(), Ways(269, 280));
            CollectionAssert.AreEquivalent(new List<(short, short, short, short)> { (8, 61, 145, 37) }, Ways(2701, 2700));
        }

        [TestMethod]
        public async Task PortalParser_CreatesTheMinilandEntrances()
        {
            var parser = new PortalParser(_loggerMock.Object, _mapDaoMock.Object, _portalDaoMock.Object, _logLanguageMock.Object);
            await parser.InsertPortalsAsync(new List<IPacket>());

            var entrances = _savedPortals.Where(p => p.Type == PortalType.Miniland)
                .Select(p => (p.SourceMapId, p.SourceX, p.SourceY, p.DestinationMapId))
                .ToList();
            CollectionAssert.AreEquivalent(new List<(short, short, short, short)>
            {
                (1, 48, 132, 20001),
                (145, 9, 171, 20001),
            }, entrances);
        }

        [TestMethod]
        public async Task PortalParser_APortalToAMapShownUnderAnotherIdLeadsToItsGrid()
        {
            var packets = new List<IPacket>
            {
                Captured.Arrival(4),
                new CMapPacket { Id = 4, IsEntering = true },
                Captured.Portal(224, 103, 2110, PortalType.MapPortal),
                Captured.Arrival(2104),
                new CMapPacket { Id = 2110, IsEntering = true },
                Captured.Portal(41, 43, 4, PortalType.MapPortal),
            };

            var parser = new PortalParser(_loggerMock.Object, _mapDaoMock.Object, _portalDaoMock.Object, _logLanguageMock.Object);
            await parser.InsertPortalsAsync(packets);

            var way = _savedPortals.Single(p => p.SourceMapId == 4);
            var back = _savedPortals.Single(p => p.SourceMapId == 2104);
            Assert.AreEqual(((short)224, (short)103, (short)2104, (short)41, (short)43),
                (way.SourceX, way.SourceY, way.DestinationMapId, way.DestinationX, way.DestinationY));
            Assert.AreEqual(((short)41, (short)43, (short)4, (short)224, (short)103),
                (back.SourceX, back.SourceY, back.DestinationMapId, back.DestinationX, back.DestinationY));
        }

        [TestMethod]
        public async Task PortalParser_CreatesTheSoulstoneRoomExit()
        {
            var parser = new PortalParser(_loggerMock.Object, _mapDaoMock.Object, _portalDaoMock.Object, _logLanguageMock.Object);
            await parser.InsertPortalsAsync(new List<IPacket>());

            var exit = _savedPortals.Single(p => p.SourceMapId == 2107);
            Assert.AreEqual(((short)11, (short)5, (short)4, (short)213, (short)111),
                (exit.SourceX, exit.SourceY, exit.DestinationMapId, exit.DestinationX, exit.DestinationY));
        }

        [TestMethod]
        public async Task PortalParser_CreatesTheGreySoulstoneRoomExit()
        {
            var parser = new PortalParser(_loggerMock.Object, _mapDaoMock.Object, _portalDaoMock.Object, _logLanguageMock.Object);
            await parser.InsertPortalsAsync(new List<IPacket>());

            var exit = _savedPortals.Single(p => p.SourceMapId == 2112);
            Assert.AreEqual(((short)11, (short)5, (short)46, (short)11, (short)43),
                (exit.SourceX, exit.SourceY, exit.DestinationMapId, exit.DestinationX, exit.DestinationY));
        }

        [TestMethod]
        public async Task PortalParser_APortalOfAMapShownOnAnotherGridStandsOnTheShownMap()
        {
            _mapDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<MapDto>
            {
                new() { MapId = 4 },
                new() { MapId = 2104 },
                new() { MapId = 2110, GridMapId = 2104 },
            });
            var deleted = new List<int>();
            _portalDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<PortalDto>
            {
                new() { PortalId = 7, SourceMapId = 4, SourceX = 224, SourceY = 103, DestinationMapId = 2104, DestinationX = 41, DestinationY = 43 },
            });
            _portalDaoMock.Setup(x => x.TryDeleteAsync(It.IsAny<IEnumerable<int>>()))
                .Callback<IEnumerable<int>>(ids => deleted.AddRange(ids))
                .ReturnsAsync(new List<PortalDto>());
            var packets = new List<IPacket>
            {
                Captured.Arrival(4),
                new CMapPacket { Id = 4, IsEntering = true },
                Captured.Portal(224, 103, 2110, PortalType.MapPortal),
                Captured.Arrival(2104),
                new CMapPacket { Id = 2110, IsEntering = true },
                Captured.Portal(41, 43, 4, PortalType.MapPortal),
            };

            var parser = new PortalParser(_loggerMock.Object, _mapDaoMock.Object, _portalDaoMock.Object, _logLanguageMock.Object);
            await parser.InsertPortalsAsync(packets);

            var way = _savedPortals.Single(p => p.SourceMapId == 4);
            var back = _savedPortals.Single(p => p.SourceMapId == 2110);
            Assert.AreEqual(((short)224, (short)103, (short)2110, (short)41, (short)43),
                (way.SourceX, way.SourceY, way.DestinationMapId, way.DestinationX, way.DestinationY));
            Assert.AreEqual(((short)41, (short)43, (short)4, (short)224, (short)103),
                (back.SourceX, back.SourceY, back.DestinationMapId, back.DestinationX, back.DestinationY));
            CollectionAssert.AreEqual(new[] { 7 }, deleted, "the portal stored before 2110 had its own map led to its grid");
        }

        [TestMethod]
        public async Task PortalParser_CreatesTheArenaExits()
        {
            var parser = new PortalParser(_loggerMock.Object, _mapDaoMock.Object, _portalDaoMock.Object, _logLanguageMock.Object);
            await parser.InsertPortalsAsync(new List<IPacket>());

            var individual = _savedPortals.Single(p => p.SourceMapId == 2006);
            var glory = _savedPortals.Single(p => p.SourceMapId == 2106);
            Assert.AreEqual(((short)37, (short)15), (individual.SourceX, individual.SourceY));
            Assert.AreEqual(((short)38, (short)3), (glory.SourceX, glory.SourceY));
            Assert.IsTrue(new[] { individual, glory }.All(p =>
                p is { DestinationMapId: 1, DestinationX: 50, DestinationY: 66, Type: PortalType.MapPortal }));
        }

        [TestMethod]
        public async Task PortalParser_SkipsPortalsToUnknownMaps()
        {
            var packets = new List<IPacket>
            {
                Captured.Arrival(1),
                Captured.Portal(100, 100, 999, PortalType.TsNormal)
            };

            var parser = new PortalParser(_loggerMock.Object, _mapDaoMock.Object, _portalDaoMock.Object, _logLanguageMock.Object);
            await parser.InsertPortalsAsync(packets);

            Assert.IsFalse(_savedPortals.Any(p => p.DestinationMapId == 999));
        }

        [TestMethod]
        public async Task APortalTheGameMovedLeadsWhereTheLastVisitShows()
        {
            _mapDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<MapDto> { new() { MapId = 229 }, new() { MapId = 237 }, new() { MapId = 2600 } });

            await ParseAsync(Captured.Arrival(229), Captured.Portal(225, 209, 2600, PortalType.MapPortal),
                Captured.Arrival(2600), Captured.Portal(36, 156, 229, PortalType.MapPortal),
                Captured.Arrival(229), Captured.Portal(225, 209, 237, PortalType.MapPortal),
                Captured.Arrival(237), Captured.Portal(36, 156, 229, PortalType.MapPortal),
                Captured.Arrival(229), Captured.Portal(225, 209, 2600, PortalType.MapPortal));

            CollectionAssert.AreEquivalent(new List<(short, short, short, short)> { (225, 209, 36, 156) }, Ways(229, 2600));
            Assert.AreEqual(0, Ways(229, 237).Count);
            Assert.AreEqual(1, Ways(237, 229).Count);
        }

        [TestMethod]
        public async Task PortalParser_SkipsDuplicatePortals()
        {
            var packets = new List<IPacket>
            {
                Captured.Arrival(1),
                Captured.Portal(100, 100, 2, PortalType.TsNormal),
                Captured.Portal(100, 100, 2, PortalType.TsNormal)
            };

            var parser = new PortalParser(_loggerMock.Object, _mapDaoMock.Object, _portalDaoMock.Object, _logLanguageMock.Object);
            await parser.InsertPortalsAsync(packets);

            var duplicatePortals = _savedPortals.Count(p => p.SourceMapId == 1 && p.SourceX == 100 && p.SourceY == 100 && p.DestinationMapId == 2);
            Assert.IsTrue(duplicatePortals <= 1);
        }
    }
}
