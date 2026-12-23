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
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.StandingCards;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService.StandingCards
{
    [TestClass]
    public class StandingCardServiceTests
    {
        private const short WeakCard = 10;
        private const short StrongCard = 11;
        private const short PotionCard = 12;

        private sealed class Rule(List<short> due) : IStandingCardRule
        {
            public bool Owns(short cardId) => cardId is WeakCard or StrongCard;

            public IEnumerable<short> CardsDue(PlayerComponentBundle character, IReadOnlySet<short> held) => due;
        }

        private readonly List<short> _due = [];
        private TestWorld World;
        private ClientSession Session;
        private IBuffService Buffs;
        private StandingCardService Service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            var cards = World.Freeze<Mock<ICardCatalog>>();
            cards.Setup(c => c.GetCard(WeakCard)).Returns(new CardDto { CardId = WeakCard, GroupId = 5, Level = 1 });
            cards.Setup(c => c.GetCard(StrongCard)).Returns(new CardDto { CardId = StrongCard, GroupId = 5, Level = 2 });
            cards.Setup(c => c.GetCard(PotionCard)).Returns(new CardDto { CardId = PotionCard, GroupId = 5, Level = 3 });
            cards.Setup(c => c.GetCardBCards(It.IsAny<short>())).Returns([]);
            Buffs = World.Create<BuffService>();
            World.Inject(Buffs);
            World.Inject<IEnumerable<IStandingCardRule>>([new Rule(_due)]);
            Service = World.Create<StandingCardService>();
        }

        [TestMethod]
        public async Task ACardSomethingElseTookOffComesBack()
        {
            await new Spec("A card that is still due comes back after something else took it off")
                .Given(TheCards_AreDue, new[] { WeakCard })
                .AndAsync(TheCardsAreRefreshed)
                .AndAsync(TheCard_IsTakenOff, WeakCard)
                .WhenAsync(TheCardsAreRefreshed)
                .Then(TheCharacterHoldsOnly_, new[] { WeakCard })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyTheStrongestOfAGroupIsGiven()
        {
            await new Spec("Of two cards that replace each other, only the stronger is given")
                .Given(TheCards_AreDue, new[] { WeakCard, StrongCard })
                .WhenAsync(TheCardsAreRefreshed)
                .Then(TheCharacterHoldsOnly_, new[] { StrongCard })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AStrongerPotionIsNotFoughtOver()
        {
            await new Spec("A standing card does not replace a stronger card of its group")
                .Given(TheCards_AreDue, new[] { WeakCard })
                .AndAsync(TheCharacterDrinksAPotion)
                .WhenAsync(TheCardsAreRefreshed)
                .Then(TheCharacterHoldsOnly_, new[] { PotionCard })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChangeShowsTheStatsOnce()
        {
            await new Spec("The stats are sent when a card changes, and not again while nothing does")
                .Given(TheCards_AreDue, new[] { WeakCard })
                .WhenAsync(TheCardsAreRefreshed)
                .AndAsync(TheCardsAreRefreshed)
                .Then(TheStatsWereSentOnce)
                .ExecuteAsync();
        }

        private void TheCards_AreDue(short[] cards) => _due.AddRange(cards);

        private Task TheCardsAreRefreshed() => Service.RefreshAsync(Session.Character);

        private Task TheCard_IsTakenOff(short cardId) => Buffs.RemoveAsync(Session.Character, cardId);

        private Task TheCharacterDrinksAPotion() =>
            Buffs.ApplyAsync(Session.Character, new CardDto { CardId = PotionCard, GroupId = 5, Level = 3, Duration = 600 }, [], null);

        private void TheCharacterHoldsOnly_(short[] cards) =>
            CollectionAssert.AreEquivalent(cards, Buffs.GetActiveBuffs(Session.Character).Select(b => b.CardId).ToArray());

        private void TheStatsWereSentOnce() => Assert.AreEqual(1, Session.LastPackets.OfType<ScPacket>().Count());
    }
}
