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
using NosCore.Data.Enumerations.Character;
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers;
using NosCore.Tests.Shared;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class SpecialistGaugeParserTests
    {
        private const short TokenSpecialist = 8712;
        private const short SynchronisedSpecialist = 8889;

        private readonly List<ItemDto> _items = [new() { VNum = TokenSpecialist }, new() { VNum = SynchronisedSpecialist }];
        private readonly List<CardDto> _cards = [new() { CardId = 4352 }, new() { CardId = 4354 }];
        private readonly List<SpecialistGaugeDto> _gauges = [];
        private readonly List<SpecialistGaugeTierDto> _tiers = [];
        private SpecialistGaugeParser _parser;

        [TestInitialize]
        public void Setup()
        {
            var items = DaoMock.Create<ItemDto, short>();
            items.Setup(s => s.LoadAllAsync()).ReturnsAsync(_items);
            var cards = DaoMock.Create<CardDto, short>();
            cards.Setup(s => s.LoadAllAsync()).ReturnsAsync(_cards);
            var gauges = DaoMock.Create<SpecialistGaugeDto, short>();
            gauges.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<SpecialistGaugeDto>>()))
                .Callback<IEnumerable<SpecialistGaugeDto>>(_gauges.AddRange)
                .ReturnsAsync(true);
            var tiers = DaoMock.Create<SpecialistGaugeTierDto, int>();
            tiers.Setup(s => s.LoadAllAsync()).ReturnsAsync(_tiers);
            tiers.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<SpecialistGaugeTierDto>>()))
                .Callback<IEnumerable<SpecialistGaugeTierDto>>(_tiers.AddRange)
                .ReturnsAsync(true);
            _parser = new SpecialistGaugeParser(items.Object, cards.Object, gauges.Object, tiers.Object,
                NullLogger<SpecialistGaugeParser>.Instance, TestLocalizers.Log);
        }

        [TestMethod]
        public async Task OnlySpecialistsInTheDataGetABar()
        {
            await _parser.InsertSpecialistGaugesAsync();

            CollectionAssert.AreEquivalent(
                new[] { (TokenSpecialist, SpecialistGaugeType.MineralTokens), (SynchronisedSpecialist, SpecialistGaugeType.AchillesSynchronisation) },
                _gauges.Select(g => (g.ItemVNum, g.Type)).ToArray());
        }

        [TestMethod]
        public async Task OnlyTheSynchronisedSpecialistHasStepsAndOnlyForCardsInTheData()
        {
            await _parser.InsertSpecialistGaugesAsync();

            CollectionAssert.AreEquivalent(
                new[] { (SynchronisedSpecialist, (short)100, (short)4352), (SynchronisedSpecialist, (short)300, (short)4354) },
                _tiers.Select(t => (t.ItemVNum, t.Points, t.CardId)).ToArray());
        }
    }
}
