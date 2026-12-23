//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.BattleService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class BadEffectAnswerTests
    {
        private const short BlackoutId = 7;
        private const short ShortBlackoutId = 100;
        private const short FreezeId = 30;
        private const short BlessingId = 60;
        private const short ReflectId = 749;
        private const short SeaCurrentId = 4377;

        private TestWorld World;
        private BuffService _buffs;
        private PlayerComponentBundle _caster;
        private PlayerComponentBundle _target;
        private Mock<ICardCatalog> _catalog;
        private readonly Dictionary<short, CardDto> _cards = new();
        private int _roll;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _caster = (await World.CreateSessionAsync()).Character;
            _target = (await World.CreateSessionAsync()).Character;
            World.Freeze<Mock<IRandomProvider>>().Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(() => _roll);
            _catalog = World.Freeze<Mock<ICardCatalog>>();
            Card(BlackoutId, 50, BuffType.Bad, DebuffFamily.Blackout);
            Card(ShortBlackoutId, 20, BuffType.Bad, DebuffFamily.Blackout);
            Card(FreezeId, 50, BuffType.Bad, DebuffFamily.None);
            Card(BlessingId, 50, BuffType.Good, DebuffFamily.None);
            Card(ReflectId, 200, BuffType.Good, DebuffFamily.None, Line(BCardEffect.TauntSkillReflectBadEffect, 0));
            Card(SeaCurrentId, 200, BuffType.Good, DebuffFamily.None, Line(BCardEffect.DurationReducedOnBlackout, 2));
            _buffs = World.Create<BuffService>();
        }

        private static BCardDto Line(BCardEffect effect, int first) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = first };

        private void Card(short id, int duration, BuffType type, DebuffFamily family, params BCardDto[] bCards)
        {
            _cards[id] = new CardDto { CardId = id, Duration = duration, BuffType = type, GroupId = id, DebuffFamily = family, Level = 1 };
            _catalog.Setup(c => c.GetCard(id)).Returns(_cards[id]);
            _catalog.Setup(c => c.GetCardBCards(id)).Returns(bCards);
        }

        private Task GiveAsync(PlayerComponentBundle bearer, short cardId) =>
            _buffs.ApplyAsync(bearer, _cards[cardId], _catalog.Object.GetCardBCards(cardId), null);

        private Task InflictAsync(short cardId, PlayerComponentBundle caster)
        {
            var line = Line(BCardEffect.BuffChanceCausing, 100);
            line.SecondData = cardId;
            return _buffs.InflictCardsAsync(_target, caster, [line]);
        }

        private double SecondsOf(short cardId)
        {
            foreach (var buff in _buffs.GetActiveBuffs(_target))
            {
                if (buff.CardId == cardId)
                {
                    return (buff.ExpiresAt - buff.StartedAt).TotalSeconds;
                }
            }

            return 0;
        }

        [TestMethod]
        [DataRow(49, true)]
        [DataRow(50, false)]
        public async Task ABadEffectGoesBackToItsCasterHalfTheTime(int roll, bool sentBack)
        {
            await GiveAsync(_target, ReflectId);
            _roll = roll;

            await InflictAsync(BlackoutId, _caster);

            Assert.AreEqual(sentBack, _buffs.HasBuff(_caster, BlackoutId));
            Assert.AreEqual(!sentBack, _buffs.HasBuff(_target, BlackoutId));
        }

        [TestMethod]
        public async Task AGoodEffectIsNotSentBack()
        {
            await GiveAsync(_target, ReflectId);

            await InflictAsync(BlessingId, _caster);

            Assert.IsTrue(_buffs.HasBuff(_target, BlessingId));
            Assert.IsFalse(_buffs.HasBuff(_caster, BlessingId));
        }

        [TestMethod]
        public async Task ABadEffectOnOneselfIsNotSentBack()
        {
            await GiveAsync(_target, ReflectId);

            await InflictAsync(BlackoutId, _target);

            Assert.IsTrue(_buffs.HasBuff(_target, BlackoutId));
        }

        [TestMethod]
        [DataRow(BlackoutId, 3)]
        [DataRow(ShortBlackoutId, 0)]
        [DataRow(FreezeId, 5)]
        public async Task ABlackoutLastsTwoSecondsLess(short cardId, int seconds)
        {
            await GiveAsync(_target, SeaCurrentId);

            await InflictAsync(cardId, _caster);

            Assert.AreEqual(seconds, SecondsOf(cardId));
        }
    }
}
