//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.SpecialistPointService;
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers;
using NosCore.Tests.Shared;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class TrainedSpecialistParserTests
    {
        [TestMethod]
        public async Task OnlyCardsInTheDataAreStored()
        {
            var saved = new List<TrainedSpecialistDto>();
            var items = DaoMock.Create<ItemDto, short>();
            items.Setup(s => s.LoadAllAsync()).ReturnsAsync([new() { VNum = 4494 }]);
            var cards = DaoMock.Create<TrainedSpecialistDto, short>();
            cards.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<TrainedSpecialistDto>>()))
                .Callback<IEnumerable<TrainedSpecialistDto>>(saved.AddRange)
                .ReturnsAsync(true);

            await new TrainedSpecialistParser(items.Object, cards.Object, NullLogger<TrainedSpecialistParser>.Instance, TestLocalizers.Log)
                .InsertTrainedSpecialistsAsync();

            Assert.AreEqual((4494, 80, 10), saved.Select(c => ((int)c.ItemVNum, (int)c.SpLevel, (int)c.Upgrade)).Single());
        }

        [TestMethod]
        public void TheLentBattleMonkCardHasNoPointLeftToSpend()
        {
            var points = new SpecialistPointService();
            var card = TrainedSpecialists.All.Single(c => c.ItemVNum == 4494);

            Assert.AreEqual(points.GetSpecialistPoints(card.SpLevel, card.Upgrade),
                card.SlDamage + card.SlDefence + card.SlElement + card.SlHp);
            Assert.AreEqual((55, 0, 40, 24), ((int)points.GetAttackLevel(card.SlDamage), (int)points.GetDefenceLevel(card.SlDefence),
                (int)points.GetElementLevel(card.SlElement), (int)points.GetHpMpLevel(card.SlHp)));
        }
    }
}
