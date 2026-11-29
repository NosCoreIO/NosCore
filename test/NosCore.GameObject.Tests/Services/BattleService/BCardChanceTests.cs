//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class BCardChanceTests
    {
        private TestWorld World;
        private ClientSession _session;
        private Mock<IRandomProvider> _random;
        private Mock<IGameEventDispatcher> _gameEvents;
        private BuffService _buffs;

        private static readonly CardDto Snarl = new() { CardId = 322, BuffType = BuffType.Bad, Duration = 100 };

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _random = World.Freeze<Mock<IRandomProvider>>();
            _gameEvents = World.Freeze<Mock<IGameEventDispatcher>>();
            _buffs = World.Create<BuffService>();
        }

        private static BCardDto[] SnarlBCards() =>
        [
            new() { CardId = 322, Type = BCardEffect.SpecialAttackNoAttack.Type(), SubType = BCardEffect.SpecialAttackNoAttack.SubType(), Chance = 50 },
            new() { CardId = 322, Type = BCardEffect.ElementResistanceLightDecreased.Type(), SubType = BCardEffect.ElementResistanceLightDecreased.SubType(), FirstData = 30, Chance = 50 },
        ];

        private BCardDto[] ActiveBCards() =>
            _buffs.GetActiveBuffs(_session.Character).Single(b => b.CardId == 322).BCards.ToArray();

        [TestMethod]
        public async Task ABCardWhoseChanceMissesIsLeftOutOfTheBuff()
        {
            _random.SetupSequence(r => r.Next(0, 100)).Returns(10).Returns(80);

            await _buffs.ApplyAsync(_session.Character, Snarl, SnarlBCards(), null);

            Assert.AreEqual(BCardEffect.SpecialAttackNoAttack, ActiveBCards().Single().Effect());
        }

        [TestMethod]
        public async Task TheBuffStillLandsWhenEveryChanceMisses()
        {
            _random.Setup(r => r.Next(0, 100)).Returns(99);

            await _buffs.ApplyAsync(_session.Character, Snarl, SnarlBCards(), null);

            Assert.AreEqual(0, ActiveBCards().Length);
        }

        [TestMethod]
        public async Task ABCardWithoutAChanceIsNeverRolled()
        {
            var bCards = SnarlBCards().Select(b => { b.Chance = 0; return b; }).ToArray();

            await _buffs.ApplyAsync(_session.Character, Snarl, bCards, null);

            Assert.AreEqual(2, ActiveBCards().Length);
            _random.Verify(r => r.Next(It.IsAny<int>(), It.IsAny<int>()), Times.Never);
        }

        [TestMethod]
        public async Task ARollThatDropsTheBlockStillTellsTheClientItEnded()
        {
            _random.SetupSequence(r => r.Next(0, 100)).Returns(10).Returns(10).Returns(99).Returns(99);
            await _buffs.ApplyAsync(_session.Character, Snarl, SnarlBCards(), null);
            _gameEvents.Invocations.Clear();

            await _buffs.ApplyAsync(_session.Character, Snarl, SnarlBCards(), null);

            _gameEvents.Verify(b => b.RaiseAsync(It.IsAny<MovementConditionChangedEvent>()), Times.Once);
        }
    }
}
