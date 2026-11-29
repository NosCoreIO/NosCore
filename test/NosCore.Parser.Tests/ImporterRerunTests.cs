//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Core.Dao;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.Database.Entities;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Parser.Parsers;
using NosCore.Tests.Shared;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class ImporterRerunTests
    {
        private const string ActDescDat =
            "# Act Data\r\n" +
            "Data 1 1 1 4\r\n" +
            "Data 2 1 2 6\r\n" +
            "Data 7 2 1 3\r\n" +
            "end\r\n" +
            "A\t1\tzts1e\r\n" +
            "A\t2\tzts2e\r\n" +
            "~\r\n";

        private TestWorld World;
        private string _folder;
        private IDao<ActDto, byte> _acts;
        private IDao<ActPartDto, byte> _actParts;
        private IDao<MapTypeDto, MapTypeType> _mapTypes;
        private IDao<RespawnMapTypeDto, RespawnType> _respawnMapTypes;
        private IDao<MapDto, short> _maps;
        private IDao<PortalDto, int> _portals;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _acts = World.Create<Dao<Act, ActDto, byte>>();
            World.Inject(_acts);
            _actParts = World.Create<Dao<ActPart, ActPartDto, byte>>();
            World.Inject(_actParts);
            _mapTypes = World.Create<Dao<NosCore.Database.Entities.MapType, MapTypeDto, MapTypeType>>();
            World.Inject(_mapTypes);
            _respawnMapTypes = World.Create<Dao<RespawnMapType, RespawnMapTypeDto, RespawnType>>();
            World.Inject(_respawnMapTypes);
            _maps = World.Create<Dao<Map, MapDto, short>>();
            World.Inject(_maps);
            _portals = World.Create<Dao<Portal, PortalDto, int>>();
            World.Inject(_portals);

            await _maps.TryInsertOrUpdateAsync(new short[] { 1, 2, 98, 145, 150, 189, 2006, 2106, 2107, 2586, 2587, 20001 }
                .Select(id => new MapDto { MapId = id, Data = [], NameI18NKey = $"map{id}" })).OrThrowAsync();

            _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            Directory.CreateDirectory(_folder);
            await File.WriteAllTextAsync(Path.Combine(_folder, "act_desc.dat"), ActDescDat);
        }

        [TestCleanup]
        public void Cleanup() => Directory.Delete(_folder, true);

        private List<string> Acts() => _acts.LoadAll().Select(a => $"{a.ActId} {a.TitleI18NKey} {a.Scene}")
            .Concat(_actParts.LoadAll().Select(p => $"{p.ActPartId} {p.ActId} {p.ActPartNumber} {p.MaxTs}"))
            .Order().ToList();

        private List<string> MapTypes() => _mapTypes.LoadAll()
            .Select(m => $"{m.MapTypeId} {m.MapTypeName} {m.PotionDelay} {m.RespawnMapTypeId} {m.ReturnMapTypeId}")
            .Concat(_respawnMapTypes.LoadAll().Select(r => $"{r.RespawnMapTypeId} {r.MapId} {r.DefaultX} {r.DefaultY} {r.Name}"))
            .Order().ToList();

        private List<string> Portals() => _portals.LoadAll()
            .Select(p => $"{p.SourceMapId} {p.SourceX} {p.SourceY} {p.DestinationMapId} {p.DestinationX} {p.DestinationY} {p.Type} {p.IsDisabled}")
            .Order().ToList();

        private static IReadOnlyList<IPacket> PortalCapture() => new List<IPacket>
        {
            Captured.Arrival(1),
            Captured.Portal(100, 100, 2, PortalType.MapPortal),
            Captured.Arrival(2),
            Captured.Portal(10, 12, 1, PortalType.MapPortal),
        };

        private Task ImportActsAsync() => World.Create<ActParser>().ImportActAsync(_folder);

        private async Task ImportMapTypesAsync()
        {
            await World.Create<RespawnMapTypeParser>().InsertRespawnMapTypeAsync();
            await World.Create<MapTypeParser>().InsertMapTypesAsync();
        }

        private Task ImportPortalsAsync() => World.Create<PortalParser>().InsertPortalsAsync(PortalCapture());

        [TestMethod]
        public async Task ASecondActImportChangesNothing()
        {
            await ImportActsAsync();
            var fresh = Acts();

            await ImportActsAsync();

            Assert.AreEqual(5, fresh.Count);
            CollectionAssert.AreEqual(fresh, Acts());
        }

        [TestMethod]
        public async Task AnActImportOverAnOldDatabaseMatchesAFreshOne()
        {
            await ImportActsAsync();
            var fresh = Acts();
            await _acts.TryInsertOrUpdateAsync(new ActDto { ActId = 1, TitleI18NKey = "stale", Scene = 0 }).OrThrowAsync();
            await _actParts.TryInsertOrUpdateAsync(new ActPartDto { ActPartId = 2, ActId = 2, ActPartNumber = 9, MaxTs = 1 }).OrThrowAsync();

            await ImportActsAsync();

            CollectionAssert.AreEqual(fresh, Acts());
        }

        [TestMethod]
        public async Task ASecondMapTypeImportChangesNothing()
        {
            await ImportMapTypesAsync();
            var fresh = MapTypes();

            await ImportMapTypesAsync();

            CollectionAssert.AreEqual(fresh, MapTypes());
        }

        [TestMethod]
        public async Task AMapTypeImportOverAnOldDatabaseMatchesAFreshOne()
        {
            await ImportMapTypesAsync();
            var fresh = MapTypes();
            await _respawnMapTypes.TryInsertOrUpdateAsync(new RespawnMapTypeDto
            {
                RespawnMapTypeId = RespawnType.DefaultAct1, MapId = 2, DefaultX = 1, DefaultY = 1, Name = "stale"
            }).OrThrowAsync();
            await _mapTypes.TryInsertOrUpdateAsync(new MapTypeDto
            {
                MapTypeId = MapTypeType.Act1, MapTypeName = "stale", PotionDelay = 1,
                RespawnMapTypeId = RespawnType.DefaultAct5, ReturnMapTypeId = RespawnType.ReturnAct5
            }).OrThrowAsync();

            await ImportMapTypesAsync();

            CollectionAssert.AreEqual(fresh, MapTypes());
        }

        [TestMethod]
        public async Task ASecondPortalImportAddsNoPortal()
        {
            await ImportPortalsAsync();
            var fresh = Portals();

            await ImportPortalsAsync();

            Assert.IsTrue(fresh.Count > 2);
            CollectionAssert.AreEqual(fresh, Portals());
        }

        [TestMethod]
        public async Task APortalImportOverAnOldDatabaseMatchesAFreshOne()
        {
            await ImportPortalsAsync();
            var fresh = Portals();
            foreach (var portal in _portals.LoadAll().Where(p => p.SourceMapId is 2107 or 1))
            {
                portal.DestinationX = 0;
                portal.DestinationY = 0;
                await _portals.TryInsertOrUpdateAsync(portal).OrThrowAsync();
            }

            await ImportPortalsAsync();

            CollectionAssert.AreEqual(fresh, Portals());
        }
    }
}
