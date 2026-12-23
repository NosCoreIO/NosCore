//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers;
using NosCore.Tests.Shared;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class MapTypeMapParserTests
    {
        private readonly List<MapDto> _maps = new();
        private readonly List<MapTypeMapDto> _existing = new();
        private readonly List<MapTypeMapDto> _saved = new();
        private MapTypeMapParser _parser;

        [TestInitialize]
        public void Setup()
        {
            var mapTypeMaps = DaoMock.Create<MapTypeMapDto, short>();
            mapTypeMaps.Setup(s => s.LoadAllAsync()).ReturnsAsync(_existing);
            mapTypeMaps.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<MapTypeMapDto>>()))
                .Callback<IEnumerable<MapTypeMapDto>>(rows => _saved.AddRange(rows))
                .ReturnsAsync(true);
            var maps = DaoMock.Create<MapDto, short>();
            maps.Setup(s => s.LoadAllAsync()).ReturnsAsync(_maps);
            _parser = new MapTypeMapParser(mapTypeMaps.Object, maps.Object);
        }

        private void GivenMaps(params short[] ids) => _maps.AddRange(ids.Select(id => new MapDto { MapId = id }));

        private List<MapTypeType> TypesOf(short mapId) =>
            _saved.Where(s => s.MapId == mapId).Select(s => s.MapTypeId).ToList();

        [TestMethod]
        [DataRow((short)1, MapTypeType.Act1)]
        [DataRow((short)3, MapTypeType.MeadowOfMine)]
        [DataRow((short)20, MapTypeType.Act2)]
        [DataRow((short)41, MapTypeType.Act3)]
        [DataRow((short)103, MapTypeType.CometPlain)]
        [DataRow((short)138, MapTypeType.CleftOfDarkness)]
        [DataRow((short)150, MapTypeType.LandOfTheDead)]
        [DataRow((short)153, MapTypeType.Act42)]
        [DataRow((short)170, MapTypeType.Act51)]
        [DataRow((short)205, MapTypeType.Act52)]
        [DataRow((short)240, MapTypeType.Act62)]
        [DataRow((short)260, MapTypeType.Act32)]
        [DataRow((short)261, MapTypeType.Oasis)]
        [DataRow((short)2630, MapTypeType.Act7)]
        [DataRow((short)2638, MapTypeType.Act7)]
        [DataRow((short)2641, MapTypeType.Act7)]
        [DataRow((short)2644, MapTypeType.CelestialSpire)]
        public async Task AMapGetsTheTypeOfItsRange(short mapId, MapTypeType type)
        {
            GivenMaps(mapId);

            await _parser.InsertMapTypeMapsAsync();

            CollectionAssert.AreEqual(new[] { type }, TypesOf(mapId));
        }

        [TestMethod]
        public async Task TheCitadelsAreAct4MapsOfTheirFaction()
        {
            GivenMaps(130, 131);

            await _parser.InsertMapTypeMapsAsync();

            CollectionAssert.AreEquivalent(new[] { MapTypeType.Act4, MapTypeType.CitadelAngel }, TypesOf(130));
            CollectionAssert.AreEquivalent(new[] { MapTypeType.Act4, MapTypeType.CitadelDemon }, TypesOf(131));
        }

        [TestMethod]
        public async Task HeavensGateAndHellsGateAreAct61MapsOfTheirSide()
        {
            GivenMaps(229, 232, 233, 236, 237);

            await _parser.InsertMapTypeMapsAsync();

            CollectionAssert.AreEquivalent(new[] { MapTypeType.Act61, MapTypeType.Act61A }, TypesOf(229));
            CollectionAssert.AreEquivalent(new[] { MapTypeType.Act61, MapTypeType.Act61A }, TypesOf(232));
            CollectionAssert.AreEquivalent(new[] { MapTypeType.Act61, MapTypeType.Act61D }, TypesOf(233));
            CollectionAssert.AreEquivalent(new[] { MapTypeType.Act61, MapTypeType.Act61D }, TypesOf(236));
            CollectionAssert.AreEqual(new[] { MapTypeType.Act61 }, TypesOf(237));
        }

        [TestMethod]
        public async Task TheRuinsBehindTheGatesDropTheirSidesLoot()
        {
            GivenMaps(2600, 2601, 2602, 2603, 2604);

            await _parser.InsertMapTypeMapsAsync();

            CollectionAssert.AreEquivalent(new[] { MapTypeType.Act61, MapTypeType.Act61A }, TypesOf(2600));
            CollectionAssert.AreEquivalent(new[] { MapTypeType.Act61, MapTypeType.Act61A }, TypesOf(2601));
            Assert.AreEqual(0, TypesOf(2602).Count);
            CollectionAssert.AreEquivalent(new[] { MapTypeType.Act61, MapTypeType.Act61D }, TypesOf(2603));
            CollectionAssert.AreEquivalent(new[] { MapTypeType.Act61, MapTypeType.Act61D }, TypesOf(2604));
        }

        [TestMethod]
        public async Task MapsMissingFromTheDatabaseAreSkipped()
        {
            GivenMaps(1);

            await _parser.InsertMapTypeMapsAsync();

            CollectionAssert.AreEqual(new short[] { 1 }, _saved.Select(s => s.MapId).ToList());
        }

        [TestMethod]
        public async Task MapsWithoutAKnownTypeAreSkipped()
        {
            GivenMaps(19, 290, 2628, 2629, 2639, 2642, 2650);

            await _parser.InsertMapTypeMapsAsync();

            Assert.AreEqual(0, _saved.Count);
        }

        [TestMethod]
        public async Task DragonveilTheUndercityAndTheDimensionsAreActsEightToTen()
        {
            GivenMaps(2700, 2750, 270, 300);

            await _parser.InsertMapTypeMapsAsync();

            CollectionAssert.AreEquivalent(
                new[] { MapTypeType.Act8, MapTypeType.Act8, MapTypeType.Act9, MapTypeType.Act10 },
                _saved.Select(m => m.MapTypeId).ToArray());
        }

        [TestMethod]
        public async Task ARerunAddsOnlyMissingPairs()
        {
            GivenMaps(1, 2);
            _existing.Add(new MapTypeMapDto { MapId = 1, MapTypeId = MapTypeType.Act1 });

            await _parser.InsertMapTypeMapsAsync();

            CollectionAssert.AreEqual(new short[] { 2 }, _saved.Select(s => s.MapId).ToList());
        }

        [TestMethod]
        public async Task TheOasisTowerFloorsAboveMap300GetTheOasisType()
        {
            GivenMaps(2615, 2620);

            await _parser.InsertMapTypeMapsAsync();

            CollectionAssert.AreEqual(new[] { MapTypeType.Oasis }, TypesOf(2615));
            CollectionAssert.AreEqual(new[] { MapTypeType.Oasis }, TypesOf(2620));
        }

        [TestMethod]
        public async Task AMapNoRangeCoversGetsNoType()
        {
            GivenMaps(2614, 2621);

            await _parser.InsertMapTypeMapsAsync();

            Assert.AreEqual(0, _saved.Count);
        }
    }
}
