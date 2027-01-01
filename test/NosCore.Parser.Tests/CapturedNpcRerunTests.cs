//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Database.Mapping;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.StaticEntities;
using NosCore.Database;
using NosCore.Database.Entities;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Parser.Parsers;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Tests.Shared;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class CapturedNpcRerunTests
    {
        private static List<IPacket> Capture() =>
        [
            Captured.Arrival(1, 10, 10),
            Captured.Npc(1, 5, 10, 10),
            Captured.Shop(5, 0, 3, "Shop"),
            Captured.Shopping(1, 5),
            Captured.ItemShop(5,
                new NInvItemSubPacket { Type = PocketType.Main, Slot = 4, VNum = 1002, Price = 500 },
                new NInvItemSubPacket { Type = PocketType.Main, Slot = 2, VNum = 1003, Price = 500 }),
            Captured.Talk(NrunRunnerType.OpenProduction, 17, 5),
            Captured.Makes(1002),
            Captured.ShowRecipe(1002),
            Captured.Materials(1, (2029, 5)),
            Captured.Talk(NrunRunnerType.Teleport, 1, 5),
            Captured.Arrival(20, 8, 87),
        ];

        private sealed class Database
        {
            private static IDao<TDto, TPk> Dao<TEntity, TDto, TPk>(Func<NosCoreContext> context) where TEntity : class where TPk : struct =>
                new Dao<TEntity, TDto, TPk>(NullLogger<Dao<TEntity, TDto, TPk>>.Instance, TestLocalizers.DaoLog, context, (IDaoMapper<TEntity, TDto>)(object)EntityMapper.Instance);

            public Database()
            {
                var options = new DbContextOptionsBuilder<NosCoreContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
                NosCoreContext Context() => new(options);
                MapNpcs = Dao<MapNpc, MapNpcDto, int>(Context);
                Shops = Dao<Shop, ShopDto, int>(Context);
                ShopItems = Dao<ShopItem, ShopItemDto, int>(Context);
                ShopSkills = Dao<ShopSkill, ShopSkillDto, int>(Context);
                Teleporters = Dao<Teleporter, TeleporterDto, short>(Context);
                Recipes = Dao<Recipe, RecipeDto, short>(Context);
                RecipeItems = Dao<RecipeItem, RecipeItemDto, short>(Context);
            }

            public IDao<MapNpcDto, int> MapNpcs { get; }
            public IDao<ShopDto, int> Shops { get; }
            public IDao<ShopItemDto, int> ShopItems { get; }
            public IDao<ShopSkillDto, int> ShopSkills { get; }
            public IDao<TeleporterDto, short> Teleporters { get; }
            public IDao<RecipeDto, short> Recipes { get; }
            public IDao<RecipeItemDto, short> RecipeItems { get; }

            public async Task ImportAsync(List<IPacket>? capture = null, bool importStock = true)
            {
                var log = TestLocalizers.Log;
                var npcMonsters = DaoMock.Create<NpcMonsterDto, short>();
                npcMonsters.Setup(s => s.LoadAllAsync()).ReturnsAsync([new NpcMonsterDto { NpcMonsterVNum = 1, CanWalk = true }, new NpcMonsterDto { NpcMonsterVNum = 2 }]);
                var npcTalks = DaoMock.Create<NpcTalkDto, short>();
                npcTalks.Setup(s => s.LoadAllAsync()).ReturnsAsync([new NpcTalkDto { DialogId = 100 }, new NpcTalkDto { DialogId = 101 }]);
                var npcTalkButtons = DaoMock.Create<NpcTalkButtonDto, Guid>();
                npcTalkButtons.Setup(s => s.LoadAllAsync()).ReturnsAsync([]);
                var items = DaoMock.Create<ItemDto, short>();
                items.Setup(s => s.LoadAllAsync()).ReturnsAsync(new short[] { 1002, 1003, 2029 }.Select(v => new ItemDto { VNum = v }).ToList());
                var packets = capture ?? Capture();
                CaptureSessions.MergeRepeatedEntities(packets);

                await new MapNpcParser(MapNpcs, npcMonsters.Object, npcTalks.Object, Shops, ShopItems, ShopSkills, Teleporters, Recipes,
                    RecipeItems, new Mock<ILogger<MapNpcParser>>().Object, log).InsertMapNpcsAsync(packets);
                await new ShopParser(Shops, ShopItems, ShopSkills, MapNpcs, new Mock<ILogger<ShopParser>>().Object, log).InsertShopsAsync(packets);
                await new TeleporterParser(Teleporters, MapNpcs, npcTalkButtons.Object, new Mock<ILogger<TeleporterParser>>().Object, log).InsertTeleportersAsync(packets);
                if (importStock)
                {
                    await new ShopItemParser(ShopItems, Shops, MapNpcs, items.Object, new Mock<ILogger<ShopItemParser>>().Object, log).InsertShopItemsAsync(packets);
                }

                await new ShopSkillParser(ShopSkills, Shops, new Mock<ILogger<ShopSkillParser>>().Object, log).InsertShopSkillsAsync(packets);
                await new RecipeParser(Recipes, RecipeItems, MapNpcs, items.Object, new Mock<ILogger<RecipeParser>>().Object, log).InsertRecipesAsync(packets);
            }

            public string Contents()
            {
                var shops = Shops.LoadAll().ToDictionary(s => s.ShopId, s => s.MapNpcId);
                var recipes = Recipes.LoadAll().ToDictionary(s => s.RecipeId);
                return string.Join("\n", new[]
                {
                    MapNpcs.LoadAll().Select(s => $"npc {s.MapNpcId} {s.MapId} {s.VNum} {s.MapX} {s.MapY} {s.Direction} {s.IsSitting}"),
                    Shops.LoadAll().Select(s => $"npc-shop {s.MapNpcId} {s.MenuType} {s.ShopType}"),
                    ShopItems.LoadAll().Select(s => $"item {shops[s.ShopId]} {s.Type} {s.Slot} {s.ItemVNum} {s.Rare} {s.Upgrade}"),
                    ShopSkills.LoadAll().Select(s => $"skill {shops[s.ShopId]} {s.Type} {s.Slot} {s.SkillVNum}"),
                    Teleporters.LoadAll().Select(s => $"teleporter {s.MapNpcId} {s.Runner} {s.Index} {s.MapId} {s.MapX} {s.MapY} {s.Type}"),
                    recipes.Values.Select(s => $"recipe {s.MapNpcId} {s.ItemVNum} {s.Amount}"),
                    RecipeItems.LoadAll().Select(s => $"material {recipes[s.RecipeId].MapNpcId} {recipes[s.RecipeId].ItemVNum} {s.ItemVNum} {s.Amount}"),
                }.SelectMany(s => s).Order());
            }
        }

        private static async Task<Database> AnEarlierImportAsync()
        {
            var database = new Database();
            await database.MapNpcs.TryInsertOrUpdateAsync(new[]
            {
                new MapNpcDto { MapNpcId = 5, MapId = 1, VNum = 1, MapX = 10, MapY = 10, Direction = 0 },
                new MapNpcDto { MapNpcId = 100, MapId = 1, VNum = 1, MapX = 10, MapY = 10, Direction = 2 },
            }).OrThrowAsync();
            await database.Shops.TryInsertOrUpdateAsync(new[]
            {
                new ShopDto { ShopId = 1, MapNpcId = 5, MenuType = 0, ShopType = 9, NameI18NKey = string.Empty },
                new ShopDto { ShopId = 2, MapNpcId = 100, MenuType = 0, ShopType = 3, NameI18NKey = string.Empty },
            }).OrThrowAsync();
            await database.ShopItems.TryInsertOrUpdateAsync(new[]
            {
                new ShopItemDto { ShopId = 1, Type = 1, Slot = 3, ItemVNum = 1002 },
                new ShopItemDto { ShopId = 1, Type = 1, Slot = 0, ItemVNum = 2029 },
                new ShopItemDto { ShopId = 2, Type = 1, Slot = 0, ItemVNum = 1003 },
            }).OrThrowAsync();
            await database.ShopSkills.TryInsertOrUpdateAsync(new[] { new ShopSkillDto { ShopId = 2, Type = 0, Slot = 0, SkillVNum = 200 } }).OrThrowAsync();
            await database.Teleporters.TryInsertOrUpdateAsync(new[]
            {
                new TeleporterDto { MapNpcId = 5, Index = 1, MapId = 20, MapX = 1, MapY = 1 },
                new TeleporterDto { MapNpcId = 100, Runner = NrunRunnerType.Teleport, Index = 1, MapId = 20, MapX = 9, MapY = 92 },
            }).OrThrowAsync();
            await database.Recipes.TryInsertOrUpdateAsync(new[]
            {
                new RecipeDto { RecipeId = 1, MapNpcId = 100, ItemVNum = 1002, Amount = 1 },
                new RecipeDto { RecipeId = 2, MapNpcId = 5, ItemVNum = 1002, Amount = 3 },
            }).OrThrowAsync();
            await database.RecipeItems.TryInsertOrUpdateAsync(new[]
            {
                new RecipeItemDto { RecipeId = 1, ItemVNum = 2029, Amount = 5 },
                new RecipeItemDto { RecipeId = 2, ItemVNum = 1003, Amount = 1 },
            }).OrThrowAsync();
            return database;
        }

        [TestMethod]
        public async Task RerunningOnAnEarlierImportGivesWhatAFreshImportGives()
        {
            var fresh = new Database();
            await fresh.ImportAsync();
            var rerun = await AnEarlierImportAsync();

            await rerun.ImportAsync();

            StringAssert.Contains(fresh.Contents(), "material 5 1002 2029 5");
            StringAssert.Contains(fresh.Contents(), "teleporter 5 Teleport 1 20 9 92");
            Assert.AreEqual(fresh.Contents(), rerun.Contents());
        }

        [TestMethod]
        public async Task AStationGetsItsDishesInMenuOrderEvenWhenAnIngredientWasMissingOnTheFirstImport()
        {
            var database = new Database();
            var items = new short[] { 2114, 2115, 2117, 2118, 2288, 2289, 2290, 2291, 2292, 2293, 2294, 2295, 2296, 2303, 2307, 2308, 2309, 2310 }
                .Select(v => new ItemDto { VNum = v }).ToList();
            var itemDao = DaoMock.Create<ItemDto, short>();
            itemDao.Setup(s => s.LoadAllAsync()).ReturnsAsync(items);
            var parser = new RecipeParser(database.Recipes, database.RecipeItems, database.MapNpcs, itemDao.Object,
                new Mock<ILogger<RecipeParser>>().Object, TestLocalizers.Log);
            await parser.InsertRecipesAsync([]);
            var first = database.Recipes.LoadAll().ToDictionary(r => r.ItemVNum, r => r.RecipeId);
            Assert.AreEqual(7, first.Count);
            Assert.IsFalse(first.ContainsKey(2290));
            Assert.IsFalse(first.ContainsKey(2291));

            items.Add(new ItemDto { VNum = 2116 });
            await parser.InsertRecipesAsync([]);
            await parser.InsertRecipesAsync([]);

            var dishes = database.Recipes.LoadAll().OrderBy(r => r.StationVNum).ThenBy(r => r.StationSlot).ToList();
            Assert.IsTrue(dishes.All(r => r.MapNpcId == null && r.ScrollVNum == null && !r.IsExchange));
            CollectionAssert.AreEqual(new short?[] { 956, 956, 956, 957, 957, 957, 959, 959, 959 }, dishes.Select(r => r.StationVNum).ToArray());
            CollectionAssert.AreEqual(new short[] { 2290, 2288, 2289, 2291, 2292, 2293, 2309, 2303, 2310 }, dishes.Select(r => r.ItemVNum).ToArray());
            CollectionAssert.AreEqual(new short[] { 1, 50, 30, 1, 50, 30, 1, 50, 30 }, dishes.Select(r => r.Amount).ToArray());
            Assert.AreEqual(first[2288], dishes[1].RecipeId);
            Assert.AreEqual(24, database.RecipeItems.LoadAll().Count());

            items.RemoveAll(i => i.VNum == 2116);
            await parser.InsertRecipesAsync([]);
            Assert.AreEqual(7, database.Recipes.LoadAll().Count());
            Assert.AreEqual(19, database.RecipeItems.LoadAll().Count());
        }

        [TestMethod]
        public async Task TheCopyIsRemovedWithEverythingHangingOffIt()
        {
            var rerun = await AnEarlierImportAsync();

            await rerun.ImportAsync();

            Assert.IsFalse(rerun.MapNpcs.LoadAll().Any(s => s.MapNpcId == 100));
            Assert.IsFalse(rerun.Shops.LoadAll().Any(s => s.MapNpcId == 100));
            Assert.IsFalse(rerun.Teleporters.LoadAll().Any(s => s.MapNpcId == 100));
            Assert.IsFalse(rerun.Recipes.LoadAll().Any(s => s.MapNpcId == 100));
            Assert.AreEqual(0, rerun.ShopSkills.LoadAll().Count());
        }

        [TestMethod]
        public async Task ACopyOnAnotherCellIsRemovedToo()
        {
            var fresh = new Database();
            await fresh.ImportAsync();
            var rerun = await AnEarlierImportAsync();
            await rerun.MapNpcs.TryInsertOrUpdateAsync(new[] { new MapNpcDto { MapNpcId = 101, MapId = 1, VNum = 1, MapX = 12, MapY = 11 } }).OrThrowAsync();
            await rerun.Shops.TryInsertOrUpdateAsync(new[] { new ShopDto { ShopId = 3, MapNpcId = 101, MenuType = 0, ShopType = 3, NameI18NKey = string.Empty } }).OrThrowAsync();

            await rerun.ImportAsync();

            Assert.AreEqual(fresh.Contents(), rerun.Contents());
        }

        [TestMethod]
        public async Task WithoutACaptureTheStoredNpcsStay()
        {
            var database = await AnEarlierImportAsync();
            var npcMonsters = DaoMock.Create<NpcMonsterDto, short>();
            npcMonsters.Setup(s => s.LoadAllAsync()).ReturnsAsync([new NpcMonsterDto { NpcMonsterVNum = 1 }]);
            var npcTalks = DaoMock.Create<NpcTalkDto, short>();
            npcTalks.Setup(s => s.LoadAllAsync()).ReturnsAsync([]);

            await new MapNpcParser(database.MapNpcs, npcMonsters.Object, npcTalks.Object, database.Shops, database.ShopItems, database.ShopSkills,
                database.Teleporters, database.Recipes, database.RecipeItems, new Mock<ILogger<MapNpcParser>>().Object, TestLocalizers.Log)
                .InsertMapNpcsAsync([]);

            Assert.AreEqual(2, database.MapNpcs.LoadAll().Count());
        }

        [TestMethod]
        public async Task EachSoulstoneRoomKeepsOnlyItsOwnStone()
        {
            // An earlier import stacked five soulstones on one cell of 2107; a packet trace shows the Pyjama
            // room with stone 932 and the Grey Soulstone's room, 2112 on the same grid, with stone 954.
            var database = new Database();
            short[] stacked = [932, 933, 934, 948, 954];
            await database.MapNpcs.TryInsertOrUpdateAsync(stacked.Select((vnum, i) =>
                new MapNpcDto { MapNpcId = 10 + i, MapId = 2107, VNum = vnum, MapX = 5, MapY = 5 }).ToList()).OrThrowAsync();
            var npcMonsters = DaoMock.Create<NpcMonsterDto, short>();
            npcMonsters.Setup(s => s.LoadAllAsync()).ReturnsAsync(stacked.Select(v => new NpcMonsterDto { NpcMonsterVNum = v }).ToList());
            var npcTalks = DaoMock.Create<NpcTalkDto, short>();
            npcTalks.Setup(s => s.LoadAllAsync()).ReturnsAsync([new NpcTalkDto { DialogId = 6314 }, new NpcTalkDto { DialogId = 7300 }]);
            var packets = new List<IPacket>
            {
                Captured.Arrival(2107, 6, 1),
                new CMapPacket { Id = 2107, IsEntering = true },
                Captured.Npc(932, 40673, 5, 5, dialog: 6314),
                Captured.Arrival(2107, 2, 7),
                new CMapPacket { Id = 2112, IsEntering = true },
                Captured.Npc(954, 40712, 5, 5, dialog: 7300),
            };
            CaptureSessions.MergeRepeatedEntities(packets);

            await new MapNpcParser(database.MapNpcs, npcMonsters.Object, npcTalks.Object, database.Shops, database.ShopItems,
                database.ShopSkills, database.Teleporters, database.Recipes, database.RecipeItems,
                new Mock<ILogger<MapNpcParser>>().Object, TestLocalizers.Log).InsertMapNpcsAsync(packets);

            CollectionAssert.AreEquivalent(new[] { "40673 2107 932 6314", "40712 2112 954 7300" },
                database.MapNpcs.LoadAll().Select(s => $"{s.MapNpcId} {s.MapId} {s.VNum} {s.Dialog}").ToList());
        }

        [TestMethod]
        public async Task IncompleteStockStopsBeforeReplacingSkillsAndRecipes()
        {
            var database = new Database();
            await database.ImportAsync();
            var id = database.Shops.LoadAll().Single().ShopId;
            await database.ShopSkills.TryInsertOrUpdateAsync(new[] { new ShopSkillDto { ShopId = id, SkillVNum = 200 } }).OrThrowAsync();

            await Assert.ThrowsExactlyAsync<IncompleteShopStockException>(() => database.ImportAsync([
                Captured.Arrival(1, 10, 10),
                Captured.Npc(1, 5, 10, 10),
                Captured.Shop(5, 0, 3, "Shop"),
                Captured.Shopping(1, 5),
                Captured.ItemShop(5,
                    new NInvItemSubPacket { Type = PocketType.Main, VNum = -3002 },
                    new NInvItemSubPacket { Type = PocketType.Main, Slot = 1, VNum = -1003 })
            ]));

            Assert.AreEqual(1003, database.ShopItems.LoadAll().Single().ItemVNum);
            Assert.AreEqual(200, database.ShopSkills.LoadAll().Single().SkillVNum);
            Assert.AreEqual(1002, database.Recipes.LoadAll().Single().ItemVNum);
            Assert.AreEqual(2029, database.RecipeItems.LoadAll().Single().ItemVNum);
        }

        [TestMethod]
        public async Task ANewMerchantDoesNotSellThePreviousMerchantsItems()
        {
            var database = new Database();
            await database.ImportAsync();

            await Assert.ThrowsExactlyAsync<IncompleteShopStockException>(() => database.ImportAsync([
                Captured.Arrival(20),
                Captured.Npc(2, 5, 10, 10),
                Captured.Shop(5, 0, 3, "Shop"),
                Captured.Shopping(1, 5),
                Captured.ItemShop(5, new NInvItemSubPacket { Type = PocketType.Main, VNum = -3002 })
            ]));

            Assert.AreEqual(2, database.MapNpcs.LoadAll().Single().VNum);
            Assert.AreEqual(5, database.Shops.LoadAll().Single().MapNpcId);
            Assert.IsEmpty(database.ShopItems.LoadAll());
        }

        [TestMethod]
        [DataRow(0, 100, false)]
        [DataRow(100, 101, false)]
        [DataRow(100, 100, true)]
        public async Task UpdatingAMerchantWithoutImportingStockLeavesItsItemsAlone(int firstDialog, int nextDialog, bool walks)
        {
            var database = new Database();
            var first = Capture();
            first[1] = Captured.Npc(1, 5, 10, 10, dialog: (short)firstDialog);
            if (walks)
            {
                first.Insert(2, Captured.NpcWalk(5, 10, 11));
            }
            await database.ImportAsync(first);
            var shop = database.Shops.LoadAll().Single();

            for (short x = 11; x <= 12; x++)
            {
                await database.ImportAsync([
                    Captured.Arrival(1),
                    Captured.Npc(1, 5, walks ? x : (short)10, 10, dialog: (short)nextDialog),
                    Captured.Shop(5, 0, 3, "Shop"),
                    Captured.Shopping(1, 5),
                    Captured.ItemShop(5, new NInvItemSubPacket { Type = PocketType.Main, VNum = -3002 })
                ], importStock: false);

                Assert.AreEqual(shop.ShopId, database.Shops.LoadAll().Single().ShopId);
                CollectionAssert.AreEquivalent(new short[] { 1002, 1003 }, database.ShopItems.LoadAll().Select(i => i.ItemVNum).ToArray());
            }
        }

        [TestMethod]
        public async Task ASecondRunChangesNothing()
        {
            var database = new Database();
            await database.ImportAsync();
            var first = database.Contents();
            var ids = database.ShopItems.LoadAll().Select(s => s.ShopItemId).Order().ToList();

            await database.ImportAsync();

            Assert.AreEqual(first, database.Contents());
            CollectionAssert.AreEqual(ids, database.ShopItems.LoadAll().Select(s => s.ShopItemId).Order().ToList());
        }
    }
}
