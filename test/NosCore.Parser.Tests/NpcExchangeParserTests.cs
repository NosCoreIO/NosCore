//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//


using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using NosCore.Parser.Parsers;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using NosCore.Tests.Shared;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class NpcExchangeParserTests
    {
        private readonly List<ItemDto> _items = new();
        private readonly List<NpcExchangeDto> _exchanges = new();
        private readonly List<NpcExchangeMaterialDto> _materials = new();
        private NpcExchangeParser _parser;

        [TestInitialize]
        public void Setup()
        {
            var items = DaoMock.Create<ItemDto, short>();
            items.Setup(s => s.LoadAllAsync()).ReturnsAsync(_items);
            var exchanges = DaoMock.Create<NpcExchangeDto, short>();
            exchanges.Setup(s => s.LoadAllAsync()).ReturnsAsync(() => _exchanges.ToList());
            exchanges.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<NpcExchangeDto>>()))
                .Callback<IEnumerable<NpcExchangeDto>>(rows => Upsert(_exchanges, rows, r => r.NpcExchangeId))
                .ReturnsAsync(true);
            var materials = DaoMock.Create<NpcExchangeMaterialDto, short>();
            materials.Setup(s => s.LoadAllAsync()).ReturnsAsync(() => _materials.ToList());
            materials.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<NpcExchangeMaterialDto>>()))
                .Callback<IEnumerable<NpcExchangeMaterialDto>>(rows => Upsert(_materials, rows, r => r.NpcExchangeMaterialId))
                .ReturnsAsync(true);
            _parser = new NpcExchangeParser(items.Object, exchanges.Object, materials.Object,
                NullLogger<NpcExchangeParser>.Instance, TestLocalizers.Log);
        }

        [TestMethod]
        public async Task TheLordDracoSealTakesItsThreeMaterials()
        {
            AllItemsExist();

            await _parser.InsertNpcExchangesAsync();

            var seal = _exchanges.Single(s => s.Runner == NrunRunnerType.ExchangeForLordDracosRaidSeal);
            Assert.AreEqual(((short)5500, (short)1), (seal.ItemVNum, seal.Amount));
            CollectionAssert.AreEquivalent(new[] { (1012, 20), (1027, 20), (1013, 20) },
                _materials.Where(s => s.NpcExchangeId == seal.NpcExchangeId).Select(s => ((int)s.ItemVNum, (int)s.Amount)).ToList());
        }

        [TestMethod]
        public async Task EachClassHasItsOwnCardForTheClaws()
        {
            AllItemsExist();

            await _parser.InsertNpcExchangesAsync();

            CollectionAssert.AreEquivalent(new short[] { 4500, 4501, 4502 },
                _exchanges.Where(s => s.Runner == NrunRunnerType.ExchangeForSP5).Select(s => s.ItemVNum).ToList());
        }

        [TestMethod]
        public async Task EricTradesEitherSweetForTheCostumeScrollAndTheRaidSeal()
        {
            AllItemsExist();

            await _parser.InsertNpcExchangesAsync();

            CollectionAssert.AreEquivalent(new[]
            {
                (NrunRunnerType.ExchangeForHalloweenCostumeScroll, 1915, 1, 2322, 10),
                (NrunRunnerType.ExchangeForHalloweenCostumeScroll2, 1915, 1, 2324, 10),
                (NrunRunnerType.ExchangeForJackOLanternSeal, 1916, 1, 2322, 30),
                (NrunRunnerType.ExchangeForJackOLanternSeal2, 1916, 1, 2324, 30),
            }, _exchanges
                .Where(s => s.Runner is NrunRunnerType.ExchangeForHalloweenCostumeScroll or NrunRunnerType.ExchangeForHalloweenCostumeScroll2
                    or NrunRunnerType.ExchangeForJackOLanternSeal or NrunRunnerType.ExchangeForJackOLanternSeal2)
                .Select(s => (s.Runner, (int)s.ItemVNum, (int)s.Amount,
                    (int)_materials.Single(m => m.NpcExchangeId == s.NpcExchangeId).ItemVNum,
                    (int)_materials.Single(m => m.NpcExchangeId == s.NpcExchangeId).Amount))
                .ToList());
        }

        [TestMethod]
        public async Task MimiMentorTradesTheNewYearWordsAndStolenGiftsForBoxes()
        {
            AllItemsExist();

            await _parser.InsertNpcExchangesAsync();

            var newYear = new[]
            {
                NrunRunnerType.ExchangeForHappyNewYearGoldenBox, NrunRunnerType.ExchangeForHappyNewYearGoldenBox_x10,
                NrunRunnerType.ExchangeForHappyNewYearBox, NrunRunnerType.ExchangeForHappyNewYearBox_x10,
                NrunRunnerType.ExchangeForNewYearGiftBox,
            };
            CollectionAssert.AreEquivalent(new[]
            {
                "ExchangeForHappyNewYearGoldenBox 1621x1 <- 1611x1",
                "ExchangeForHappyNewYearGoldenBox_x10 1621x10 <- 1611x10",
                "ExchangeForHappyNewYearBox 1622x1 <- 1612x1",
                "ExchangeForHappyNewYearBox_x10 1622x10 <- 1612x10",
                "ExchangeForNewYearGiftBox 5083x1 <- 5085x5 5086x5",
            }, _exchanges.Where(s => newYear.Contains(s.Runner))
                .Select(s => $"{s.Runner} {s.ItemVNum}x{s.Amount} <- " + string.Join(' ', _materials
                    .Where(m => m.NpcExchangeId == s.NpcExchangeId).OrderBy(m => m.ItemVNum).Select(m => $"{m.ItemVNum}x{m.Amount}")))
                .ToList());
        }

        [TestMethod]
        public async Task TheSeasonalExchangesTakeWhatTheirDialogsAsk()
        {
            AllItemsExist();

            await _parser.InsertNpcExchangesAsync();

            var seasonal = new[]
            {
                NrunRunnerType.OldExchangeForChristmasGiftBox, NrunRunnerType.OldExchangeForChristmasSnowmanRaidSeal,
                NrunRunnerType.ExchangeForEasterEggFairy, NrunRunnerType.ExchangeForEasterGrasslinSeal,
                NrunRunnerType.ExchangeForRedMagicalFairy, NrunRunnerType.ExchangeForHalloweenBox,
                NrunRunnerType.ExchangeForThanksgivingGiftBox, NrunRunnerType.ExchangeForJackOLanternSealPlusHalloweenBlessing,
                NrunRunnerType.ExchangeForSealedChristmasVessel, NrunRunnerType.ExchangeForSealedChristmasVessel2,
                NrunRunnerType.ExchangeForChristmasSnowmanRaidSeal, NrunRunnerType.ExchangeForChristmasSnowmanRaidSeal2,
                NrunRunnerType.OldExchangeForChristmasReindeerAntlers,
            };
            CollectionAssert.AreEquivalent(new[]
            {
                "OldExchangeForChristmasGiftBox 1370x1 <- 1367x5 1368x5 1369x5",
                "OldExchangeForChristmasSnowmanRaidSeal 1371x1 <- 1367x8 1368x8 1369x8",
                "ExchangeForEasterEggFairy 538x1 <- 1406x1 1407x1 1408x1 1409x1 1410x1",
                "ExchangeForEasterGrasslinSeal 1234x1 <- 1230x3 1231x3 1233x3 gold 20000",
                "ExchangeForRedMagicalFairy 920x1 <- 1300x20",
                "ExchangeForHalloweenBox 1539x1 <- 2314x10 dialog 6",
                "ExchangeForHalloweenBox 1540x1 <- 2314x10 dialog 9",
                "ExchangeForHalloweenBox 1541x1 <- 2314x10 dialog 10",
                "ExchangeForThanksgivingGiftBox 5040x1 <- 5038x5",
                "ExchangeForJackOLanternSealPlusHalloweenBlessing 1916x1 <- 1917x1 card 375",
                "ExchangeForSealedChristmasVessel 5064x1 <- 2327x30",
                "ExchangeForSealedChristmasVessel2 5064x1 <- 2326x30",
                "ExchangeForChristmasSnowmanRaidSeal 1371x1 <- 2327x30",
                "ExchangeForChristmasSnowmanRaidSeal2 1371x1 <- 2326x30",
                "OldExchangeForChristmasReindeerAntlers 1578x1 <- 1576x3",
            }, _exchanges.Where(s => seasonal.Contains(s.Runner))
                .Select(s => $"{s.Runner} {s.ItemVNum}x{s.Amount} <- " + string.Join(' ', _materials
                    .Where(m => m.NpcExchangeId == s.NpcExchangeId).OrderBy(m => m.ItemVNum).Select(m => $"{m.ItemVNum}x{m.Amount}"))
                    + (s.Gold > 0 ? $" gold {s.Gold}" : "") + (s.Dialog is { } dialog ? $" dialog {dialog}" : "")
                    + (s.CardId is { } card ? $" card {card}" : ""))
                .ToList());
        }

        [TestMethod]
        public async Task ReturningTheLentGlacerusCardGivesTheStoneAndTheScroll()
        {
            AllItemsExist();

            await _parser.InsertNpcExchangesAsync();

            CollectionAssert.AreEquivalent(new[]
            {
                "4504x1 + 5518x1 <- 4494x1",
                "4504x1 + 5518x1 <- 4495x1",
                "4504x1 + 5518x1 <- 4496x1",
            }, _exchanges.Where(s => s.Runner == NrunRunnerType.GetQuestReturnBorrowedPowder)
                .Select(s => $"{s.ItemVNum}x{s.Amount} + {s.BonusItemVNum}x{s.BonusAmount} <- " + string.Join(' ', _materials
                    .Where(m => m.NpcExchangeId == s.NpcExchangeId).Select(m => $"{m.ItemVNum}x{m.Amount}")))
                .ToList());
        }

        [TestMethod]
        public async Task ImportingTwiceKeepsOneRowPerExchange()
        {
            AllItemsExist();

            await _parser.InsertNpcExchangesAsync();
            await _parser.InsertNpcExchangesAsync();

            Assert.AreEqual(NpcExchanges.All.Count, _exchanges.Count);
            Assert.AreEqual(NpcExchanges.All.Sum(s => s.Materials.Length), _materials.Count);
        }

        [TestMethod]
        public void EveryExchangeHasADialogHandler()
        {
            var handled = typeof(NpcExchangeHandler).Assembly.GetTypes()
                .Where(t => t.IsSubclassOf(typeof(NpcExchangeHandler)) && !t.IsAbstract)
                .Select(t => ((NpcExchangeHandler)RuntimeHelpers.GetUninitializedObject(t)).Runner)
                .ToHashSet();

            CollectionAssert.AreEqual(Array.Empty<NrunRunnerType>(),
                NpcExchanges.All.Select(s => s.Runner).Where(r => !handled.Contains(r)).Distinct().ToArray());
        }

        [TestMethod]
        public async Task AnExchangeWithAnUnknownItemIsLeftOut()
        {
            AllItemsExist();
            _items.RemoveAll(s => s.VNum == 5917);

            await _parser.InsertNpcExchangesAsync();

            Assert.IsFalse(_exchanges.Any(s => s.Runner == NrunRunnerType.ExchangeForGrenigasRaidSeal));
        }

        private void AllItemsExist() =>
            _items.AddRange(NpcExchanges.All.SelectMany(s => s.Materials.Select(m => m.ItemVNum).Append(s.ItemVNum)
                    .Concat(s.Bonus is { } bonus ? [bonus.ItemVNum] : []))
                .Distinct().Select(v => new ItemDto { VNum = v }));

        private static void Upsert<T>(List<T> stored, IEnumerable<T> rows, System.Func<T, short> key)
        {
            foreach (var row in rows)
            {
                stored.RemoveAll(s => key(s) == key(row));
                stored.Add(row);
            }
        }
    }
}
