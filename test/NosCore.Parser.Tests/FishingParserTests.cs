//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.StaticEntities;
using NosCore.Database.Entities;
using NosCore.Parser.Parsers;
using NosCore.Tests.Shared;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class FishingParserTests
    {
        private const short KnownMap = 1;
        private const string FishDat =
            "VNUM\t0\r\n" +
            "LEVEL\t1\t50\r\n" +
            "MAPT\t2\r\n" +
            "MAP\t0\t1\r\n" +
            "MAP\t1\t999\r\n" +
            "POST\t0\t3\r\n" +
            "POS\t0\t0\t10\t20\t2\r\n" +
            "POS\t0\t1\t10\t20\t4\r\n" +
            "POS\t0\t2\t11\t20\t2\r\n" +
            "POST\t1\t1\r\n" +
            "POS\t1\t0\t5\t6\t2\r\n" +
            "ITEMT\t2\r\n" +
            "ITEM\t0\t10400\t9990\r\n" +
            "ITEM\t1\t10402\t10\r\n" +
            "BASICT\t1\r\n" +
            "BASIC\t0\t9500\t100\r\n";
        private const string ItemDat =
            "\tVNUM\t10400\t0\r\n\tDATA\t0\t0\t1\t0\r\n" +
            "\tVNUM\t10402\t0\r\n\tDATA\t2\t0\t3\t0\r\n" +
            "\tVNUM\t9500\t0\r\n\tDATA\t0\t0\t0\t0\r\n";

        private readonly TempFolder _folder = new();
        private IDao<FishDto, short> _fish;
        private IDao<FishingGroundDto, short> _grounds;
        private IDao<FishingSpotDto, short> _spots;
        private IDao<FishingCatchDto, short> _catches;
        private FishingParser _parser;

        [TestInitialize]
        public async Task SetupAsync()
        {
            var world = await TestWorld.CreateAsync();
            world.Inject(_fish = world.Create<Dao<Fish, FishDto, short>>());
            world.Inject(_grounds = world.Create<Dao<FishingGround, FishingGroundDto, short>>());
            world.Inject(_spots = world.Create<Dao<FishingSpot, FishingSpotDto, short>>());
            world.Inject(_catches = world.Create<Dao<FishingCatch, FishingCatchDto, short>>());
            IDao<MapDto, short> maps = world.Create<Dao<Map, MapDto, short>>();
            world.Inject(maps);
            Assert.IsTrue(await maps.TryInsertOrUpdateAsync([new MapDto { MapId = KnownMap, Data = [], NameI18NKey = "map1" }]));
            await File.WriteAllTextAsync(Path.Combine(_folder, "fish.dat"), FishDat);
            await File.WriteAllTextAsync(Path.Combine(_folder, "Item.dat"), ItemDat);
            _parser = world.Create<FishingParser>();
        }

        [TestCleanup]
        public void Cleanup() => _folder.Dispose();

        [TestMethod]
        public async Task AGroundKeepsItsSpotsOnKnownMapsAndItsCatches()
        {
            await _parser.InsertFishingAsync(_folder);

            var ground = (await _grounds.LoadAllAsync()).Single();
            Assert.AreEqual(((byte)1, (byte)50, (short)9409), (ground.LevelMinimum, ground.LevelMaximum, ground.TitleVNum));
            CollectionAssert.AreEquivalent(new[] { (KnownMap, (short)10, (short)20), (KnownMap, (short)11, (short)20) },
                (await _spots.LoadAllAsync()).Select(s => (s.MapId, s.MapX, s.MapY)).ToArray());
            CollectionAssert.AreEquivalent(new[] { ((short)10400, 99900, false), ((short)10402, 100, false), ((short)9500, 100, true) },
                (await _catches.LoadAllAsync()).Select(c => (c.ItemVNum, c.Chance, c.IsExtra)).ToArray());
        }

        [TestMethod]
        public async Task AFishGetsItsLogRowAndTheSizesOfItsGrade()
        {
            await _parser.InsertFishingAsync(_folder);

            var fish = (await _fish.LoadAllAsync()).ToDictionary(f => f.ItemVNum);
            Assert.AreEqual(2, fish.Count);
            Assert.AreEqual(((byte)0, false, (short)5, (short)20), (fish[10400].LogIndex, fish[10400].IsLegendary, fish[10400].MinimumSize, fish[10400].MaximumSize));
            Assert.AreEqual(((byte)2, true, (short)150, (short)400), (fish[10402].LogIndex, fish[10402].IsLegendary, fish[10402].MinimumSize, fish[10402].MaximumSize));
        }

        [TestMethod]
        public async Task ParsingAgainAddsNothing()
        {
            await _parser.InsertFishingAsync(_folder);
            await _parser.InsertFishingAsync(_folder);

            Assert.AreEqual((2, 1, 2, 3), ((await _fish.LoadAllAsync()).Count(), (await _grounds.LoadAllAsync()).Count(),
                (await _spots.LoadAllAsync()).Count(), (await _catches.LoadAllAsync()).Count()));
        }
    }
}
