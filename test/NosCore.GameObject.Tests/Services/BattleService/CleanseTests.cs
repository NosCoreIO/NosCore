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
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class CleanseTests
    {
        private TestWorld World;
        private ClientSession _session;
        private BuffService _buffs;
        private int _roll;
        private readonly Dictionary<short, CardDto> _cards = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            var catalog = World.Freeze<Mock<ICardCatalog>>();
            catalog.Setup(c => c.GetCard(It.IsAny<short>())).Returns((short id) => _cards.GetValueOrDefault(id));
            catalog.Setup(c => c.GetCardBCards(It.IsAny<short>())).Returns([]);
            World.Freeze<Mock<IRandomProvider>>().Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(() => _roll);
            World.UseRealHandlersOf<BCardLandedEvent>();
            _buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(_buffs);
            await ApplyAsync(Card(1, BuffType.Bad, 3));
            await ApplyAsync(Card(2, BuffType.Bad, 5));
            await ApplyAsync(Card(3, BuffType.Good, 2));
            await ApplyAsync(Card(4, BuffType.Good, 4));
        }

        private CardDto Card(short id, BuffType type, byte level, short groupId = 0, CardKind kind = CardKind.General)
        {
            var card = new CardDto { CardId = id, BuffType = type, Level = level, Duration = 600, GroupId = groupId, Kind = kind };
            _cards[id] = card;
            return card;
        }

        private Task ApplyAsync(CardDto card, params BCardDto[] bCards) => _buffs.ApplyAsync(_session.Character, card, bCards, null);

        private static BCardDto Effect(BCardEffect effect, int first, int second = 0) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second };

        private short[] Active() => _buffs.GetActiveBuffs(_session.Character).Select(b => b.CardId).OrderBy(i => i).ToArray();

        [TestMethod]
        public async Task AHitTakenMayShakeOffOneDebuffUpToTheCardsLevel()
        {
            await ApplyAsync(Card(9, BuffType.Good, 1), Effect(BCardEffect.SummonedMonsterAttackRemoveDebuffOnHitChance, 4, 50));

            await _buffs.ShakeOffDebuffAsync(_session.Character);

            CollectionAssert.AreEqual(new short[] { 2, 3, 4, 9 }, Active());
        }

        [TestMethod]
        public async Task ACountedCleanseTakesOnlyThatManyDebuffsUpToItsLevel()
        {
            await ApplyAsync(Card(5, BuffType.Bad, 4));
            await ApplyAsync(Card(6, BuffType.Bad, 9));

            await ApplyAsync(Card(9, BuffType.Good, 1), Effect(BCardEffect.RemoveDebuffsUpToLevel, 1, 5));

            Assert.AreEqual(1, new short[] { 1, 2, 5 }.Count(id => !Active().Contains(id)));
            CollectionAssert.IsSubsetOf(new short[] { 3, 4, 6, 9 }, Active());
        }

        [TestMethod]
        public async Task ACountedCleanseTakesEveryDebuffUpToItsLevelWhenThereAreFewer()
        {
            await ApplyAsync(Card(9, BuffType.Good, 1), Effect(BCardEffect.RemoveDebuffsUpToLevel, 4, 3));

            CollectionAssert.AreEqual(new short[] { 2, 3, 4, 9 }, Active());
        }

        [TestMethod]
        public async Task AFailedRollShakesOffNothing()
        {
            await ApplyAsync(Card(9, BuffType.Good, 1), Effect(BCardEffect.SummonedMonsterAttackRemoveDebuffOnHitChance, 4, 50));
            _roll = 60;

            await _buffs.ShakeOffDebuffAsync(_session.Character);

            CollectionAssert.AreEqual(new short[] { 1, 2, 3, 4, 9 }, Active());
        }

        [TestMethod]
        public async Task ASkillRemovesEveryBadEffectUpToItsLevel()
        {
            await _buffs.InflictCardsAsync(_session.Character, null, [Effect(BCardEffect.LightAndShadowRemoveBadEffects, 4)]);

            CollectionAssert.AreEqual(new short[] { 2, 3, 4 }, Active());
        }

        [TestMethod]
        public async Task ASkillRemovesEveryGoodEffectUpToItsLevel()
        {
            await _buffs.InflictCardsAsync(_session.Character, null, [Effect(BCardEffect.LightAndShadowRemoveGoodEffects, 3)]);

            CollectionAssert.AreEqual(new short[] { 1, 2, 4 }, Active());
        }

        [TestMethod]
        public async Task RemovingGoodEffectsLeavesTheStaticBuffs()
        {
            await _buffs.ApplyPermanentAsync(_session.Character, Card(20, BuffType.Good, 1), []);

            await _buffs.InflictCardsAsync(_session.Character, null, [Effect(BCardEffect.LightAndShadowRemoveGoodEffects, 3)]);

            CollectionAssert.AreEqual(new short[] { 1, 2, 4, 20 }, Active());
        }

        [TestMethod]
        public async Task CancellingBuffsLeavesTheBadEffects()
        {
            await _buffs.InflictCardsAsync(_session.Character, null, [Effect(BCardEffect.TimeCircleSkillsCancelAllBuff, 1)]);

            CollectionAssert.AreEqual(new short[] { 1, 2 }, Active());
        }

        [TestMethod]
        public async Task ACleanseCastOnOthersLeavesItsCasterAlone()
        {
            await _buffs.InflictCasterCardsAsync(_session.Character, [Effect(BCardEffect.LightAndShadowRemoveBadEffects, 4)]);

            CollectionAssert.AreEqual(new short[] { 1, 2, 3, 4 }, Active());
        }

        [TestMethod]
        public async Task ACleanseTheSkillGivesItsCasterLandsOnlyOnTheCaster()
        {
            var forTheCaster = Effect(BCardEffect.LightAndShadowRemoveBadEffects, 4);
            forTheCaster.AppliesToCaster = true;

            await _buffs.InflictCardsAsync(_session.Character, null, [forTheCaster]);
            CollectionAssert.AreEqual(new short[] { 1, 2, 3, 4 }, Active());

            await _buffs.InflictCasterCardsAsync(_session.Character, [forTheCaster]);
            CollectionAssert.AreEqual(new short[] { 2, 3, 4 }, Active());
        }

        [TestMethod]
        public async Task ACleanseOnItsCasterRollsOnce()
        {
            var forTheCaster = Effect(BCardEffect.SpecialisationBuffResistanceRemoveBadEffects, 50, 5);
            forTheCaster.AppliesToCaster = true;
            var rolls = 0;
            World.Freeze<Mock<IRandomProvider>>().Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(() => rolls++ == 0 ? 99 : 0);
            var buffs = World.Create<BuffService>();

            await buffs.InflictCardsAsync(_session.Character, _session.Character, [forTheCaster]);
            await buffs.InflictCasterCardsAsync(_session.Character, [forTheCaster]);

            Assert.AreEqual(1, rolls);
            CollectionAssert.AreEqual(new short[] { 1, 2, 3, 4 }, Active());
        }

        [TestMethod]
        public async Task ACardThatRemovesBadEffectsDoesSoWhenItLands()
        {
            await ApplyAsync(Card(10, BuffType.Good, 1), Effect(BCardEffect.SpecialisationBuffResistanceRemoveBadEffects, 100, 5));

            CollectionAssert.AreEqual(new short[] { 3, 4, 10 }, Active());
        }

        [TestMethod]
        public async Task AFailedRollRemovesNothing()
        {
            _roll = 99;

            await ApplyAsync(Card(10, BuffType.Good, 1), Effect(BCardEffect.SpecialisationBuffResistanceRemoveBadEffects, 50, 5));

            CollectionAssert.AreEqual(new short[] { 1, 2, 3, 4, 10 }, Active());
        }

        [TestMethod]
        public async Task ACardCanStripGoodBuffsBelowALevel()
        {
            await ApplyAsync(Card(10, BuffType.Bad, 1), Effect(BCardEffect.SpecialisationBuffResistanceRemoveBuffBelowLevel, 100, 4));

            CollectionAssert.AreEqual(new short[] { 1, 2, 4, 10 }, Active());
        }

        [TestMethod]
        public async Task ASkillCancelsTheCardsOfOneGroupUpToItsLevel()
        {
            await ApplyAsync(Card(10, BuffType.Bad, 2, groupId: 7));
            await ApplyAsync(Card(11, BuffType.Bad, 4, groupId: 8));
            await ApplyAsync(Card(12, BuffType.Bad, 1, groupId: 9));

            await _buffs.InflictCardsAsync(_session.Character, null, [Effect(BCardEffect.BuffCancelGroupOfEffects, 7, 3)]);

            CollectionAssert.AreEqual(new short[] { 1, 2, 3, 4, 11, 12 }, Active());
        }

        [TestMethod]
        public async Task CancellingAGroupLeavesItsHigherLevelCards()
        {
            await ApplyAsync(Card(10, BuffType.Bad, 4, groupId: 7));

            await _buffs.InflictCardsAsync(_session.Character, null, [Effect(BCardEffect.BuffCancelGroupOfEffects, 7, 3)]);

            CollectionAssert.AreEqual(new short[] { 1, 2, 3, 4, 10 }, Active());
        }

        [TestMethod]
        public async Task ASkillCounteractsPoisonsUpToItsLevel()
        {
            await ApplyAsync(Card(10, BuffType.Bad, 2, groupId: 7, kind: CardKind.Toxic));
            await ApplyAsync(Card(11, BuffType.Bad, 3, groupId: 8, kind: CardKind.Toxic));
            await ApplyAsync(Card(12, BuffType.Bad, 4, groupId: 9, kind: CardKind.Toxic));
            await ApplyAsync(Card(13, BuffType.Bad, 1, groupId: 10, kind: CardKind.Disease));

            await _buffs.InflictCardsAsync(_session.Character, null, [Effect(BCardEffect.BuffCounteractPoison, 3, 3)]);

            CollectionAssert.AreEqual(new short[] { 1, 2, 3, 4, 12, 13 }, Active());
        }
    }
}
