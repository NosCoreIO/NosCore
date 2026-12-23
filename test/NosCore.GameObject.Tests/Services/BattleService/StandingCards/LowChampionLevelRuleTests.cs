//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.StandingCards;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService.StandingCards
{
    [TestClass]
    public class LowChampionLevelRuleTests
    {
        private const short HeroicMartialArts = 1424;

        private ClientSession _session;
        private LowChampionLevelRule _rule;

        [TestInitialize]
        public async Task SetupAsync()
        {
            var world = await TestWorld.CreateAsync();
            _session = await world.CreateSessionAsync();
            world.Freeze<Mock<ICardCatalog>>().Setup(c => c.GetTriggeredCard(CardTrigger.LowChampionLevelCharacter))
                .Returns(new CardDto { CardId = HeroicMartialArts, Trigger = CardTrigger.LowChampionLevelCharacter, LastChampionLevel = 79 });
            _rule = world.Create<LowChampionLevelRule>();
        }

        [TestMethod]
        [DataRow(0, false)]
        [DataRow(1, true)]
        [DataRow(79, true)]
        [DataRow(80, false)]
        public void ItIsDueFromTheFirstChampionLevelToTheLastOneOfTheCard(int championLevel, bool due)
        {
            _session.Character.HeroLevel = (byte)championLevel;

            Assert.AreEqual(due, _rule.CardsDue(_session.Character, new HashSet<short>()).Contains(HeroicMartialArts));
        }

        [TestMethod]
        public void ADeadCharacterIsNotGivenIt()
        {
            _session.Character.HeroLevel = 5;
            _session.Character.IsAlive = false;

            Assert.IsFalse(_rule.CardsDue(_session.Character, new HashSet<short>()).Any());
        }
    }
}
