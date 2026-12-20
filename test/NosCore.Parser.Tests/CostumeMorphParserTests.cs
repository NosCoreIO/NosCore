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
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers;
using NosCore.Shared.I18N;
using NosCore.Tests.Shared;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class CostumeMorphParserTests
    {
        private const short HalloweenCostumeScroll = 1913;
        private const short BookOfHalloweenTransformation = 1914;
        private const short YakWarrior = 446;
        private const short StrongWhitewitch = 438;
        private const short IceCostumeScroll = 1947;
        private const short Kangpen = 544;
        private const short IceWitch = 552;

        private readonly List<ItemDto> _items = new();
        private readonly List<NpcMonsterDto> _monsters = new();
        private readonly List<CostumeMorphDto> _saved = new();
        private readonly List<CostumeMorphDto> _stored = new();
        private readonly List<int> _deleted = new();
        private CostumeMorphParser _parser;

        [TestInitialize]
        public void Setup()
        {
            var items = DaoMock.Create<ItemDto, short>();
            items.Setup(s => s.LoadAllAsync()).ReturnsAsync(_items);
            var monsters = DaoMock.Create<NpcMonsterDto, short>();
            monsters.Setup(s => s.LoadAllAsync()).ReturnsAsync(_monsters);
            var rows = DaoMock.Create<CostumeMorphDto, int>();
            rows.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<CostumeMorphDto>>()))
                .Callback<IEnumerable<CostumeMorphDto>>(r => _saved.AddRange(r))
                .ReturnsAsync(true);
            rows.Setup(s => s.LoadAllAsync()).ReturnsAsync(_stored);
            rows.Setup(s => s.TryDeleteAsync(It.IsAny<IEnumerable<int>>()))
                .Callback<IEnumerable<int>>(ids => _deleted.AddRange(ids))
                .ReturnsAsync(new List<CostumeMorphDto>());
            _parser = new CostumeMorphParser(items.Object, monsters.Object, rows.Object,
                NullLogger<CostumeMorphParser>.Instance, TestLocalizers.Log);
            _monsters.AddRange(CostumeScrolls.All.Values.SelectMany(v => v).Distinct()
                .Select(v => new NpcMonsterDto { NpcMonsterVNum = v }));
        }

        [TestMethod]
        public async Task TheHalloweenCostumeScrollGivesItsTenMonsterLooks()
        {
            _items.Add(new ItemDto { VNum = HalloweenCostumeScroll });

            await _parser.InsertCostumeMorphsAsync();

            var looks = _saved.Where(r => r.ItemVNum == HalloweenCostumeScroll).Select(r => r.Morph).ToList();
            Assert.AreEqual(10, looks.Count);
            CollectionAssert.Contains(looks, 1_000_000 + YakWarrior);
            CollectionAssert.Contains(looks, 1_000_000 + StrongWhitewitch);
        }

        [TestMethod]
        public async Task TheBookOfHalloweenTransformationGivesTheFirstFive()
        {
            _items.Add(new ItemDto { VNum = BookOfHalloweenTransformation });

            await _parser.InsertCostumeMorphsAsync();

            Assert.AreEqual(5, _saved.Count);
            CollectionAssert.DoesNotContain(_saved.Select(r => r.Morph).ToList(), 1_000_000 + StrongWhitewitch);
        }

        [TestMethod]
        public async Task TheIceCostumeScrollGivesTheTracedGlacernonLooks()
        {
            _items.Add(new ItemDto { VNum = IceCostumeScroll });

            await _parser.InsertCostumeMorphsAsync();

            var looks = _saved.Select(r => r.Morph).ToList();
            Assert.AreEqual(2, looks.Count);
            CollectionAssert.Contains(looks, 1_000_000 + Kangpen);
            CollectionAssert.Contains(looks, 1_000_000 + IceWitch);
            CollectionAssert.DoesNotContain(looks, 1_000_000 + YakWarrior);
        }

        [TestMethod]
        public async Task ARerunDropsTheRowsTheTableNoLongerHolds()
        {
            _items.Add(new ItemDto { VNum = IceCostumeScroll });
            _stored.AddRange(Enumerable.Range(1, 9).Select(id => new CostumeMorphDto { CostumeMorphId = id }));

            await _parser.InsertCostumeMorphsAsync();

            CollectionAssert.AreEquivalent(Enumerable.Range(3, 7).ToList(), _deleted);
        }

        [TestMethod]
        public async Task EveryRowHasItsOwnId()
        {
            _items.Add(new ItemDto { VNum = HalloweenCostumeScroll });
            _items.Add(new ItemDto { VNum = BookOfHalloweenTransformation });

            await _parser.InsertCostumeMorphsAsync();

            Assert.AreEqual(15, _saved.Count);
            Assert.AreEqual(_saved.Count, _saved.Select(r => r.CostumeMorphId).Distinct().Count());
        }

        [TestMethod]
        public async Task ItemsAndMonstersMissingFromTheDataAreSkipped()
        {
            _items.Add(new ItemDto { VNum = HalloweenCostumeScroll });
            _monsters.RemoveAll(m => m.NpcMonsterVNum != YakWarrior);

            await _parser.InsertCostumeMorphsAsync();

            Assert.AreEqual(1_000_000 + YakWarrior, _saved.Single().Morph);
        }
    }
}
