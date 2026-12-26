//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers;
using NosCore.Shared.I18N;
using NosCore.Tests.Shared;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class MapSpotParserTests
    {
        private readonly List<MapDto> _maps = new();
        private readonly List<MapSpotDto> _saved = new();
        private MapSpotParser _parser;

        [TestInitialize]
        public void Setup()
        {
            var maps = DaoMock.Create<MapDto, short>();
            maps.Setup(s => s.LoadAllAsync()).ReturnsAsync(_maps);
            var rows = DaoMock.Create<MapSpotDto, MapSpotType>();
            rows.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<MapSpotDto>>()))
                .Callback<IEnumerable<MapSpotDto>>(r => _saved.AddRange(r))
                .ReturnsAsync(true);
            _parser = new MapSpotParser(maps.Object, rows.Object,
                NullLogger<MapSpotParser>.Instance, TestLocalizers.Log);
        }

        [TestMethod]
        public async Task EverySpotIsWrittenOnItsMap()
        {
            _maps.AddRange(new short[] { 98, 130, 131, 132, 133, 134, 170, 2631, 20001 }.Select(id => new MapDto { MapId = id }));

            await _parser.InsertMapSpotsAsync();

            Assert.AreEqual(System.Enum.GetValues<MapSpotType>().Length, _saved.Count);
            var gate = _saved.Single(s => s.MapSpotType == MapSpotType.Act4RaidGate);
            Assert.AreEqual((short)134, gate.MapId);
            Assert.AreEqual((short)139, gate.MapX);
            Assert.AreEqual((short)99, gate.MapY);
            var landing = _saved.Single(s => s.MapSpotType == MapSpotType.Act4ShipLandingDemon);
            Assert.AreEqual((short)131, landing.MapId);
            Assert.AreEqual((short)5, landing.Size);
            var cliff = _saved.Single(s => s.MapSpotType == MapSpotType.SunsetCliff);
            Assert.AreEqual(((short)98, (short)15, (short)24, (short)1), (cliff.MapId, cliff.MapX, cliff.MapY, cliff.Size));
        }

        [TestMethod]
        public async Task SpotsOnMapsMissingFromTheDataAreSkipped()
        {
            _maps.Add(new MapDto { MapId = 134 });

            await _parser.InsertMapSpotsAsync();

            CollectionAssert.AreEquivalent(new[] { MapSpotType.Act4RaidGate, MapSpotType.Act4RaidReturn },
                _saved.Select(s => s.MapSpotType).ToArray());
        }
    }
}
