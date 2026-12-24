//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers;
using NosCore.Shared.I18N;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Tests.Shared;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class MapTypeParserTests
    {
        private readonly List<MapTypeDto> _saved = new();
        private readonly List<RespawnMapTypeDto> _savedRespawns = new();

        [TestInitialize]
        public async Task Setup()
        {
            var mapTypes = DaoMock.Create<MapTypeDto, MapTypeType>();
            mapTypes.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<MapTypeDto>>()))
                .Callback<IEnumerable<MapTypeDto>>(rows => _saved.AddRange(rows))
                .ReturnsAsync(true);
            var respawns = DaoMock.Create<RespawnMapTypeDto, RespawnType>();
            respawns.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<RespawnMapTypeDto>>()))
                .Callback<IEnumerable<RespawnMapTypeDto>>(rows => _savedRespawns.AddRange(rows))
                .ReturnsAsync(true);
            var logLanguage = TestLocalizers.Log;
            await new MapTypeParser(mapTypes.Object, NullLogger<MapTypeParser>.Instance, logLanguage).InsertMapTypesAsync();
            await new RespawnMapTypeParser(respawns.Object, NullLogger<RespawnMapTypeParser>.Instance, logLanguage).InsertRespawnMapTypeAsync();
        }

        [TestMethod]
        public void EachMapTypeIsStoredOnce() =>
            Assert.AreEqual(_saved.Count, _saved.Select(m => m.MapTypeId).Distinct().Count());

        [TestMethod]
        public void EachRespawnTypeIsStoredOnce() =>
            Assert.AreEqual(_savedRespawns.Count, _savedRespawns.Select(r => r.RespawnMapTypeId).Distinct().Count());

        [TestMethod]
        [DataRow(MapTypeType.Act7)]
        [DataRow(MapTypeType.CelestialSpire)]
        [DataRow(MapTypeType.Act8)]
        [DataRow(MapTypeType.LandOfLife)]
        [DataRow(MapTypeType.Act9)]
        [DataRow(MapTypeType.Act10)]
        public void MonstersFromAct7OnCarryTenTimesTheGold(MapTypeType type) =>
            Assert.AreEqual(10, (int)_saved.Single(m => m.MapTypeId == type).GoldMultiplier);

        [TestMethod]
        [DataRow(MapTypeType.Act52, false)]
        [DataRow(MapTypeType.Oasis, false)]
        [DataRow(MapTypeType.Act61, true)]
        [DataRow(MapTypeType.Act62, true)]
        [DataRow(MapTypeType.Act7, true)]
        [DataRow(MapTypeType.Act10, true)]
        public void ChampionExperienceStartsInAct6(MapTypeType type, bool given) =>
            Assert.AreEqual(given, _saved.Single(m => m.MapTypeId == type).GivesChampionExperience);

        [TestMethod]
        public void EveryRespawnAMapTypePointsToIsStored()
        {
            var stored = _savedRespawns.Select(r => r.RespawnMapTypeId).ToHashSet();
            foreach (var mapType in _saved)
            {
                Assert.IsTrue(mapType.RespawnMapTypeId is null || stored.Contains(mapType.RespawnMapTypeId.Value), mapType.MapTypeName);
                Assert.IsTrue(mapType.ReturnMapTypeId is null || stored.Contains(mapType.ReturnMapTypeId.Value), mapType.MapTypeName);
            }
        }

        [TestMethod]
        public void EveryRespawnTypeHasAStoredRow()
        {
            var stored = _savedRespawns.Select(r => r.RespawnMapTypeId).ToHashSet();
            foreach (var type in System.Enum.GetValues<RespawnType>())
            {
                Assert.IsTrue(stored.Contains(type), type.ToString());
            }
        }

        [TestMethod]
        public void TheOasisRevivesOnItsOwnButSharesThePointOfReturnOfAct1()
        {
            var oasis = _saved.Single(m => m.MapTypeId == MapTypeType.Oasis);
            Assert.AreEqual(RespawnType.DefaultOasis, oasis.RespawnMapTypeId);
            Assert.AreEqual(RespawnType.ReturnAct1, oasis.ReturnMapTypeId);
        }

        [TestMethod]
        public void Act1To3MapsShareOnePlaceOfRevival()
        {
            foreach (var act in _saved.Where(m => m.MapTypeId is MapTypeType.Act1 or MapTypeType.Act2 or MapTypeType.Act3))
            {
                Assert.AreEqual(RespawnType.DefaultAct1, act.RespawnMapTypeId, act.MapTypeName);
                Assert.AreEqual(RespawnType.ReturnAct1, act.ReturnMapTypeId, act.MapTypeName);
            }
        }

        [TestMethod]
        [DataRow(MapTypeType.Act8)]
        [DataRow(MapTypeType.LandOfLife)]
        public void APlaceSetInDragonveilIsKeptForItsActAlone(MapTypeType type)
        {
            Assert.AreEqual(RespawnType.DefaultAct8, _saved.Single(m => m.MapTypeId == type).RespawnMapTypeId);
            Assert.AreEqual((short)1, _savedRespawns.Single(r => r.RespawnMapTypeId == RespawnType.DefaultAct8).MapId);
        }

        [TestMethod]
        public void Act4MapsHaveALongPotionDelayAndNoRespawn()
        {
            foreach (var act4 in _saved.Where(m => m.MapTypeId is MapTypeType.Act4 or MapTypeType.Act42))
            {
                Assert.AreEqual((short)5000, act4.PotionDelay);
                Assert.IsNull(act4.RespawnMapTypeId);
            }
        }

        [TestMethod]
        public void Act1RespawnsInNosville()
        {
            var act1 = _saved.Single(m => m.MapTypeId == MapTypeType.Act1);
            Assert.AreEqual(RespawnType.DefaultAct1, act1.RespawnMapTypeId);
            var respawn = _savedRespawns.Single(r => r.RespawnMapTypeId == RespawnType.DefaultAct1);
            Assert.AreEqual(((short)1, (short)80, (short)116), (respawn.MapId, respawn.DefaultX, respawn.DefaultY));
        }
    }
}
