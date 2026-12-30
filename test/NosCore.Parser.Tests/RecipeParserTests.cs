//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Parser.Parsers;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Tests.Shared;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class RecipeParserTests
    {
        private Mock<IDao<RecipeDto, short>> _recipeDao;
        private Mock<IDao<RecipeItemDto, short>> _recipeItemDao;
        private List<RecipeDto> _savedRecipes;
        private List<RecipeItemDto> _savedItems;
        private RecipeParser _parser;

        [TestInitialize]
        public void Setup()
        {
            _savedRecipes = [];
            _savedItems = [];
            _recipeDao = DaoMock.Create<RecipeDto, short>();
            _recipeDao.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<RecipeDto>());
            _recipeDao.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<RecipeDto>>()))
                .Callback<IEnumerable<RecipeDto>>(recipes =>
                {
                    foreach (var recipe in recipes)
                    {
                        recipe.RecipeId = (short)(_savedRecipes.Count + 1);
                        _savedRecipes.Add(recipe);
                    }
                })
                .ReturnsAsync(true);
            _recipeItemDao = DaoMock.Create<RecipeItemDto, short>();
            _recipeItemDao.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<RecipeItemDto>>()))
                .Callback<IEnumerable<RecipeItemDto>>(items => _savedItems.AddRange(items))
                .ReturnsAsync(true);
            _recipeItemDao.Setup(x => x.TryDeleteAsync(It.IsAny<IEnumerable<short>>()))
                .ReturnsAsync(new List<RecipeItemDto>());

            var mapNpcDao = DaoMock.Create<MapNpcDto, int>();
            mapNpcDao.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<MapNpcDto> { new() { MapNpcId = 1897 }, new() { MapNpcId = 1895 } });
            var itemDao = DaoMock.Create<ItemDto, short>();
            itemDao.Setup(x => x.LoadAllAsync()).ReturnsAsync(new short[] { 1002, 1003, 2029, 2097, 2102, 2131, 1246 }
                .Select(v => new ItemDto { VNum = v })
                .Append(new ItemDto { VNum = 1241, ItemType = ItemType.Production, Effect = ItemEffectType.OpenProduction })
                .Append(new ItemDto { VNum = 2024, ItemType = ItemType.Potion })
                .ToList());

            _parser = new RecipeParser(_recipeDao.Object, _recipeItemDao.Object, mapNpcDao.Object, itemDao.Object,
                new Mock<ILogger<RecipeParser>>().Object, TestLocalizers.Log);
        }

        private static List<IPacket> Packets(params IPacket[] packets) => [.. packets];

        [TestMethod]
        public async Task AListedRecipeTakesTheMaterialsShownForIt()
        {
            await _parser.InsertRecipesAsync(Packets(
                Captured.Talk(NrunRunnerType.OpenProduction, 17, 1897),
                Captured.Makes(1002, 1003),
                Captured.ShowRecipe(1002),
                new NcifPacket { Type = VisualType.Npc, TargetId = 1897 },
                Captured.Materials(10, (2029, 10), (2097, 10), (2102, 30))));

            var recipe = _savedRecipes.Single();
            Assert.AreEqual(1897, recipe.MapNpcId);
            Assert.AreEqual(1002, recipe.ItemVNum);
            Assert.AreEqual(10, recipe.Amount);
            CollectionAssert.AreEqual(new short[] { 2029, 2097, 2102 }, _savedItems.Select(s => s.ItemVNum).ToList());
            CollectionAssert.AreEqual(new short[] { 10, 10, 30 }, _savedItems.Select(s => s.Amount).ToList());
            Assert.IsTrue(_savedItems.All(s => s.RecipeId == recipe.RecipeId));
        }

        [TestMethod]
        public async Task AnExchangeListedByAnNpcTakesTheItemsShownForIt()
        {
            await _parser.InsertRecipesAsync(Packets(
                Captured.Talk(NrunRunnerType.OpenProduction, 30, 1897),
                Captured.Exchanges(1002, 1003),
                Captured.ShowExchange(1003),
                Captured.ExchangeCost(1, (2029, 25))));

            var recipe = _savedRecipes.Single();
            Assert.IsTrue(recipe.IsExchange);
            Assert.AreEqual(1003, recipe.ItemVNum);
            Assert.AreEqual(1, recipe.Amount);
            Assert.AreEqual(2029, _savedItems.Single().ItemVNum);
            Assert.AreEqual(25, _savedItems.Single().Amount);
        }

        [TestMethod]
        public async Task AProductionRecipeIsNotAnExchange()
        {
            await _parser.InsertRecipesAsync(Packets(
                Captured.Talk(NrunRunnerType.OpenProduction, 17, 1897),
                Captured.Makes(1002),
                Captured.ShowRecipe(1002),
                Captured.Materials(10, (2029, 10))));

            Assert.IsFalse(_savedRecipes.Single().IsExchange);
        }

        [TestMethod]
        public async Task ARecipeWithoutMaterialsIsSkipped()
        {
            await _parser.InsertRecipesAsync(Packets(
                Captured.Talk(NrunRunnerType.OpenProduction, 17, 1897),
                Captured.Makes(1002, 1003),
                Captured.ShowRecipe(1002)));

            Assert.AreEqual(0, _savedRecipes.Count);
        }

        [TestMethod]
        public async Task MaterialsAreOnlyKeptForTheNpcThatListsTheItem()
        {
            await _parser.InsertRecipesAsync(Packets(
                Captured.Talk(NrunRunnerType.OpenProduction, 17, 1897),
                Captured.Makes(1002),
                Captured.Talk(NrunRunnerType.OpenProduction, 18, 1895),
                Captured.Makes(2131),
                Captured.ShowRecipe(1002),
                Captured.Materials(10, (2029, 10))));

            Assert.AreEqual(0, _savedRecipes.Count);
        }

        [TestMethod]
        public async Task AnAnswerIsNotReusedForALaterQuestion()
        {
            await _parser.InsertRecipesAsync(Packets(
                Captured.Talk(NrunRunnerType.OpenProduction, 17, 1897),
                Captured.Makes(1002, 1003),
                Captured.ShowRecipe(1002),
                Captured.Materials(10, (2029, 10)),
                Captured.ShowExchange(1003),
                Captured.Materials(1, (2097, 5))));

            Assert.AreEqual(1002, _savedRecipes.Single().ItemVNum);
        }

        [TestMethod]
        public async Task AScrollRecipeIsTakenFromTheScrollUsedInTheMainPocket()
        {
            await _parser.InsertRecipesAsync(Packets(
                Captured.MainPocket((0, 2024), (5, 1241)),
                Captured.Use(PocketType.Main, 5),
                Captured.Makes(1246),
                Captured.ShowRecipe(1246),
                Captured.Materials(1, (1241, 1), (2029, 5), (2097, 5))));

            var recipe = _savedRecipes.Single();
            Assert.AreEqual((short)1241, recipe.ScrollVNum);
            Assert.IsNull(recipe.MapNpcId);
            Assert.AreEqual(1246, recipe.ItemVNum);
            CollectionAssert.AreEqual(new short[] { 1241, 2029, 2097 }, _savedItems.Select(s => s.ItemVNum).ToList());
        }

        [TestMethod]
        public async Task AProductionToolListsItsRecipesWithoutATrace()
        {
            var itemDao = DaoMock.Create<ItemDto, short>();
            itemDao.Setup(x => x.LoadAllAsync()).ReturnsAsync(new short[] { 22, 1027, 2035 }
                .Select(v => new ItemDto { VNum = v })
                .Append(new ItemDto { VNum = 1039, ItemType = ItemType.Production, Effect = ItemEffectType.OpenProduction, EffectValue = 2 })
                .ToList());
            var parser = new RecipeParser(_recipeDao.Object, _recipeItemDao.Object, DaoMock.Create<MapNpcDto, int>().Object,
                itemDao.Object, new Mock<ILogger<RecipeParser>>().Object, TestLocalizers.Log);

            await parser.InsertRecipesAsync(Packets());

            var recipe = _savedRecipes.Single();
            Assert.AreEqual((short)1039, recipe.ScrollVNum);
            Assert.AreEqual(22, recipe.ItemVNum);
            Assert.AreEqual(1, recipe.Amount);
            CollectionAssert.AreEquivalent(new[] { (1027, 30), (1039, 1), (2035, 32) },
                _savedItems.Select(s => ((int)s.ItemVNum, (int)s.Amount)).ToList());
        }

        [TestMethod]
        public async Task EveryItemNamingAProductionListOpensItsRecipes()
        {
            var itemDao = DaoMock.Create<ItemDto, short>();
            itemDao.Setup(x => x.LoadAllAsync()).ReturnsAsync(new short[] { 13280, 13301 }
                .Select(v => new ItemDto { VNum = v, ItemType = ItemType.Production, Effect = ItemEffectType.OpenProduction, EffectValue = 156 })
                .Append(new ItemDto { VNum = 273 })
                .ToList());
            var parser = new RecipeParser(_recipeDao.Object, _recipeItemDao.Object, DaoMock.Create<MapNpcDto, int>().Object,
                itemDao.Object, new Mock<ILogger<RecipeParser>>().Object, TestLocalizers.Log);

            await parser.InsertRecipesAsync(Packets());

            CollectionAssert.AreEquivalent(new short?[] { 13280, 13301 },
                _savedRecipes.Where(s => s.ItemVNum == 273).Select(s => s.ScrollVNum).ToList());
        }

        [TestMethod]
        public async Task AnNpcWindowAlsoListsWhatItsKindOfNpcMakes()
        {
            var parser = NpcParser(2308, 4491, 4532, 5959);

            await parser.InsertRecipesAsync(Packets(
                Captured.Talk(NrunRunnerType.OpenProduction, 17, 1897),
                Captured.Makes(4491),
                Captured.ShowRecipe(4491),
                Captured.Materials(1, (5959, 15))));

            CollectionAssert.AreEquivalent(new short[] { 4491, 4532 }, _savedRecipes.Select(s => s.ItemVNum).ToList());
            Assert.IsTrue(_savedRecipes.All(s => s.MapNpcId == 1897 && !s.IsExchange));
        }

        [TestMethod]
        public async Task AnNpcWhoseWindowWasNeverOpenedMakesWhatItsKindOfNpcMakes()
        {
            var materials = NpcRecipes.All.Where(s => s.NpcVNum == 3385).SelectMany(s => s.Materials).Select(s => s.VNum).ToArray();
            var parser = NpcParser(3385, [2723, 2724, 2725, 2726, .. materials]);

            await parser.InsertRecipesAsync(Packets());

            CollectionAssert.AreEquivalent(new short[] { 2723, 2724, 2725, 2726 }, _savedRecipes.Select(s => s.ItemVNum).ToList());
            Assert.IsTrue(_savedRecipes.All(s => s.MapNpcId == 1897 && !s.IsExchange));
        }

        [TestMethod]
        public async Task WhatTheCaptureShowsOutranksTheNpcTable()
        {
            var parser = NpcParser(1345, 4036, 1873);

            await parser.InsertRecipesAsync(Packets(
                Captured.Talk(NrunRunnerType.OpenProduction, 30, 1897),
                Captured.Exchanges(4036),
                Captured.ShowExchange(4036),
                Captured.ExchangeCost(1, (1873, 20))));

            Assert.IsTrue(_savedRecipes.Single().IsExchange);
            Assert.AreEqual(20, _savedItems.Single().Amount);
        }

        [TestMethod]
        public async Task ARecipeCanMakeMoreThanAByteHolds()
        {
            var parser = NpcParser(305, 1002, 1014, 1013);

            await parser.InsertRecipesAsync(Packets(
                Captured.Talk(NrunRunnerType.OpenProduction, 17, 1897),
                Captured.Makes(1002),
                Captured.ShowRecipe(1002),
                Captured.Materials(10, (2029, 3))));

            Assert.AreEqual(999, _savedRecipes.Single(s => s.ItemVNum == 1014).Amount);
        }

        private RecipeParser NpcParser(short npcVNum, params short[] items)
        {
            var mapNpcDao = DaoMock.Create<MapNpcDto, int>();
            mapNpcDao.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<MapNpcDto> { new() { MapNpcId = 1897, VNum = npcVNum } });
            var itemDao = DaoMock.Create<ItemDto, short>();
            itemDao.Setup(x => x.LoadAllAsync()).ReturnsAsync(items.Select(v => new ItemDto { VNum = v }).ToList());
            return new RecipeParser(_recipeDao.Object, _recipeItemDao.Object, mapNpcDao.Object, itemDao.Object,
                new Mock<ILogger<RecipeParser>>().Object, TestLocalizers.Log);
        }

        [TestMethod]
        public async Task UsingAnItemThatIsNotAScrollListsNothing()
        {
            await _parser.InsertRecipesAsync(Packets(
                Captured.MainPocket((0, 2024), (5, 1241)),
                Captured.Use(PocketType.Main, 0),
                Captured.Makes(1246),
                Captured.ShowRecipe(1246),
                Captured.Materials(1, (2029, 5))));

            Assert.AreEqual(0, _savedRecipes.Count);
        }

        [TestMethod]
        public async Task AScrollMovedIntoASlotIsFollowed()
        {
            await _parser.InsertRecipesAsync(Packets(
                Captured.MainPocket((0, 2024)),
                Captured.MainPocketChange(7, 1241),
                Captured.Use(PocketType.Main, 7),
                Captured.Makes(1246),
                Captured.ShowRecipe(1246),
                Captured.Materials(1, (2029, 5))));

            Assert.AreEqual((short)1241, _savedRecipes.Single().ScrollVNum);
        }

        [TestMethod]
        public async Task AnNpcRecipeIsNotCreditedToAScrollUsedEarlier()
        {
            await _parser.InsertRecipesAsync(Packets(
                Captured.MainPocket((5, 1241)),
                Captured.Use(PocketType.Main, 5),
                Captured.Talk(NrunRunnerType.OpenProduction, 17, 1897),
                Captured.Makes(1002),
                Captured.ShowRecipe(1002),
                Captured.Materials(10, (2029, 10))));

            var recipe = _savedRecipes.Single();
            Assert.AreEqual(1897, recipe.MapNpcId);
            Assert.IsNull(recipe.ScrollVNum);
        }

        [TestMethod]
        public async Task AnNpcNeverAskedForARecipeTakesTheMaterialsAnotherNpcShows()
        {
            await _parser.InsertRecipesAsync(Packets(
                Captured.Talk(NrunRunnerType.OpenProduction, 17, 1897),
                Captured.Makes(1002),
                Captured.ShowRecipe(1002),
                Captured.Materials(10, (2029, 10), (2097, 5)),
                Captured.Talk(NrunRunnerType.OpenProduction, 17, 1895),
                Captured.Makes(1002)));

            CollectionAssert.AreEquivalent(new[] { 1897, 1895 }, _savedRecipes.Select(s => s.MapNpcId ?? 0).ToList());
            Assert.IsTrue(_savedRecipes.All(s => s.ItemVNum == 1002 && s.Amount == 10));
            Assert.AreEqual(4, _savedItems.Count);
            Assert.AreEqual(2, _savedItems.Select(s => s.RecipeId).Distinct().Count());
        }

        [TestMethod]
        public async Task ALateAnswerShownOnceIsOutvotedByTheOtherNpcs()
        {
            await _parser.InsertRecipesAsync(Packets(
                Captured.Talk(NrunRunnerType.OpenProduction, 17, 1897),
                Captured.Makes(1002),
                Captured.ShowRecipe(1002),
                Captured.Materials(1, (2102, 5)),
                Captured.ShowRecipe(1002),
                Captured.Materials(10, (2029, 10)),
                Captured.Talk(NrunRunnerType.OpenProduction, 17, 1895),
                Captured.Makes(1002),
                Captured.ShowRecipe(1002),
                Captured.Materials(10, (2029, 10))));

            Assert.AreEqual(2, _savedRecipes.Count);
            Assert.IsTrue(_savedRecipes.All(s => s.Amount == 10));
            Assert.IsTrue(_savedItems.All(s => s.ItemVNum == 2029 && s.Amount == 10));
        }

        [TestMethod]
        public async Task RecipesShownAsOftenOneWayAsTheOtherAreSkipped()
        {
            await _parser.InsertRecipesAsync(Packets(
                Captured.Talk(NrunRunnerType.OpenProduction, 17, 1897),
                Captured.Makes(1002),
                Captured.ShowRecipe(1002),
                Captured.Materials(1, (2102, 5)),
                Captured.Talk(NrunRunnerType.OpenProduction, 17, 1895),
                Captured.Makes(1002),
                Captured.ShowRecipe(1002),
                Captured.Materials(10, (2029, 10))));

            Assert.AreEqual(0, _savedRecipes.Count);
        }

        [TestMethod]
        public async Task AListShownAfterAnNpcsDialogIsCreditedToThatNpc()
        {
            await _parser.InsertRecipesAsync(Packets(
                Captured.Talk(NrunRunnerType.OpenProduction, 30, 1897),
                Captured.Exchanges(1003),
                new NpcReqPacket { Type = VisualType.Npc, TargetId = 1895, Data = 451 },
                Captured.Makes(1002),
                Captured.ShowRecipe(1002),
                Captured.Materials(10, (2029, 10))));

            Assert.AreEqual(1895, _savedRecipes.Single().MapNpcId);
        }

        [TestMethod]
        public async Task AStationMenuDoesNotGiveItsDishesToThePreviousNpcOrScroll()
        {
            var menu = Captured.Makes(1002);
            menu.EndOfList = PdtsePacket.CookingMarker;
            await _parser.InsertRecipesAsync(Packets(
                new NpcReqPacket { Type = VisualType.Npc, TargetId = 1895, Data = 451 },
                menu, Captured.ShowRecipe(1002), Captured.Materials(50, (2029, 3)),
                Captured.MainPocket((5, 1241)),
                Captured.Use(PocketType.Main, 5),
                menu, Captured.ShowRecipe(1002), Captured.Materials(50, (2029, 3))));

            Assert.AreEqual(0, _savedRecipes.Count);
        }

        [TestMethod]
        public async Task AListShownOnAnotherMapIsNotCreditedToTheLastNpc()
        {
            await _parser.InsertRecipesAsync(Packets(
                Captured.Talk(NrunRunnerType.OpenProduction, 17, 1897),
                Captured.Arrival(1),
                Captured.Makes(1002),
                Captured.ShowRecipe(1002),
                Captured.Materials(10, (2029, 10))));

            Assert.AreEqual(0, _savedRecipes.Count);
        }
    }
}
