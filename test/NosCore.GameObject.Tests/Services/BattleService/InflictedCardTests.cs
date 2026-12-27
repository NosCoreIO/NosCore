//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NodaTime.Testing;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class InflictedCardTests
    {
        private const short StunCardId = 7;

        private BuffService _service;
        private Mock<ICardCatalog> _catalog;
        private Mock<IRandomProvider> _random;
        private Mock<IDebuffResistanceService> _resistance;
        private MapWorld _world;
        private IAliveEntity _target;
        private IAliveEntity _caster;

        private const short BlessingCardId = 8;

        private static readonly CardDto StunCard = new() { CardId = StunCardId, Duration = 30, BuffType = BuffType.Bad };

        private static readonly CardDto BlessingCard = new() { CardId = BlessingCardId, Duration = 30, BuffType = BuffType.Good };

        private static readonly List<BCardDto> StunCardEffects = new()
        {
            new BCardDto { CardId = StunCardId, Type = BCardType.CardType.SpecialActions, FirstData = 1 }
        };

        private static BCardDto Declares(BCardEffect effect, int percent, short cardId) =>
            new()
            {
                Type = effect.Type(),
                SubType = effect.SubType(),
                FirstData = (short)percent,
                SecondData = cardId
            };

        [TestInitialize]
        public void Setup()
        {
            _catalog = new Mock<ICardCatalog>();
            _catalog.Setup(c => c.GetCard(StunCardId)).Returns(StunCard);
            _catalog.Setup(c => c.GetCardBCards(StunCardId)).Returns(StunCardEffects);
            _catalog.Setup(c => c.GetCard(BlessingCardId)).Returns(BlessingCard);
            _catalog.Setup(c => c.GetCardBCards(BlessingCardId)).Returns(new List<BCardDto>());

            _random = new Mock<IRandomProvider>();
            var clock = new FakeClock(Instant.FromUtc(2026, 1, 1, 0, 0));
            _world = new MapWorld(clock);
            _target = Entity();
            _caster = Entity(id: 2);

            _resistance = new Mock<IDebuffResistanceService>();
            _service = new BuffService(clock,
                _catalog.Object, _random.Object, _resistance.Object, new Mock<IGameEventDispatcher>().Object, new Mock<ITargetResolver>().Object);
        }

        // A bundle carrying only the three components the buff path reads. MapInstance comes off
        // NpcStateComponent and is left null, so ApplyAsync stores the buff and sends no packet.
        private IAliveEntity Entity(bool immuneToDebuffs = false, ElementType element = ElementType.Neutral, long id = 1) =>
            new MonsterComponentBundle(
                _world.Exclusive(w => w.Create(
                    new EntityIdentityComponent(id, VisualType.Monster),
                    new BuffStateComponent(new ConcurrentDictionary<short, BuffInstance>()),
                    new NpcDataComponent(333, 0, 1, 0, 0, 0),
                    new NpcStateComponent { NpcMonster = new NpcMonsterDto { CantDebuff = immuneToDebuffs, Element = (byte)element } })),
                _world);

        private void RollGives(int value) => _random.Setup(r => r.Next(0, 100)).Returns(value);

        private Task Inflict(params BCardDto[] declared) =>
            _service.InflictCardsAsync(_target, _caster, declared);

        [TestMethod]
        public async Task TheCardTheSkillNamesIsTheOneApplied()
        {
            RollGives(0);

            await Inflict(Declares(BCardEffect.BuffChanceCausing, 60, StunCardId));

            var buff = _service.GetActiveBuffs(_target);
            Assert.AreEqual(1, buff.Count);
            Assert.AreEqual(StunCardId, System.Linq.Enumerable.First(buff).CardId);
            CollectionAssert.AreEqual(StunCardEffects,
                (System.Collections.ICollection)System.Linq.Enumerable.First(buff).BCards);
            Assert.AreSame(_caster, System.Linq.Enumerable.First(buff).Caster);
        }

        [TestMethod]
        [DataRow(BCardRecipient.Enemy, 1, false)]
        [DataRow(BCardRecipient.EnemiesInArea, 1, false)]
        [DataRow(BCardRecipient.Enemy, 0, true)]
        [DataRow(BCardRecipient.EnemiesInArea, 0, true)]
        [DataRow(BCardRecipient.EveryoneHit, 1, true)]
        public async Task AMonstersCardIsHeldBackOnMostBlowsUnlessItIsForEveryoneHit(BCardRecipient recipient, int roll, bool lands)
        {
            RollGives(0);
            _random.Setup(r => r.Next(0, 30)).Returns(roll);
            var line = Declares(BCardEffect.BuffChanceCausing, 100, StunCardId);
            line.Recipient = recipient;

            await Inflict(line);

            Assert.AreEqual(lands, _service.HasBuff(_target, StunCardId));
        }

        [TestMethod]
        public async Task ABadCardTheTargetFullyResistsDoesNotLand()
        {
            RollGives(0);
            ResistanceIs(-100);

            await Inflict(Declares(BCardEffect.BuffChanceCausing, 100, StunCardId));

            Assert.AreEqual(0, _service.GetActiveBuffs(_target).Count);
        }

        [TestMethod]
        public async Task ABadCardLandsWhenTheRollBeatsThePartialResistance()
        {
            RollGives(50);
            ResistanceIs(-30);

            await Inflict(Declares(BCardEffect.BuffChanceCausing, 100, StunCardId));

            Assert.AreEqual(1, _service.GetActiveBuffs(_target).Count);
        }

        [TestMethod]
        public async Task ABadCardIsShruggedOffWhenTheRollFallsInTheResistance()
        {
            RollGives(50);
            ResistanceIs(-60);

            await Inflict(Declares(BCardEffect.BuffChanceCausing, 100, StunCardId));

            Assert.AreEqual(0, _service.GetActiveBuffs(_target).Count);
        }

        [TestMethod]
        public async Task ResistanceDoesNotStopAGoodCard()
        {
            RollGives(0);
            ResistanceIs(-100);

            await Inflict(Declares(BCardEffect.BuffChanceCausing, 100, BlessingCardId));

            Assert.AreEqual(1, _service.GetActiveBuffs(_target).Count);
        }

        private void ResistanceIs(int modifier) =>
            _resistance.Setup(r => r.ChanceModifier(_target, It.IsAny<CardDto>(), It.IsAny<IReadOnlyCollection<BuffInstance>>()))
                .Returns(modifier);

        [TestMethod]
        [DataRow(-100, 1)]
        [DataRow(0, 0)]
        public async Task APlayerWhoResistsABadCardIsTold(int modifier, int lines)
        {
            var world = await TestWorld.CreateAsync();
            var session = await world.CreateSessionAsync();
            _target = session.Character;
            _resistance.Setup(r => r.ChanceModifier(It.IsAny<IAliveEntity>(), It.IsAny<CardDto>(), It.IsAny<IReadOnlyCollection<BuffInstance>>()))
                .Returns(modifier);

            await Inflict(Declares(BCardEffect.BuffChanceCausing, 100, StunCardId));

            Assert.AreEqual(lines, session.LastPackets.OfType<SayiPacket>().Count(p => p is
                { Type: SayColorType.WhiteTimeout, Message: Game18NConstString.ImmunitizedAgainstEffect }));
        }

        [TestMethod]
        public async Task AFailedRollAppliesNothing()
        {
            RollGives(60);

            await Inflict(Declares(BCardEffect.BuffChanceCausing, 60, StunCardId));

            Assert.AreEqual(0, _service.GetActiveBuffs(_target).Count);
        }

        [TestMethod]
        public async Task AHundredPercentAlwaysLands()
        {
            RollGives(99);

            await Inflict(Declares(BCardEffect.BuffChanceCausing, 100, StunCardId));

            Assert.IsTrue(_service.HasBuff(_target, StunCardId));
        }

        [TestMethod]
        public async Task ZeroPercentNeverLands()
        {
            RollGives(0);

            await Inflict(Declares(BCardEffect.BuffChanceCausing, 0, StunCardId));

            Assert.AreEqual(0, _service.GetActiveBuffs(_target).Count);
        }

        [TestMethod]
        public async Task TheRemovingSubtypeRemovesInsteadOfApplying()
        {
            RollGives(0);
            await _service.ApplyAsync(_target, StunCard, StunCardEffects, _caster);
            Assert.IsTrue(_service.HasBuff(_target, StunCardId));

            await Inflict(Declares(BCardEffect.BuffChanceRemoving, 100, StunCardId));

            Assert.IsFalse(_service.HasBuff(_target, StunCardId));
        }

        [TestMethod]
        public async Task OtherEffectTypesAreLeftAlone()
        {
            RollGives(0);

            await Inflict(new BCardDto
            {
                Type = BCardType.CardType.AttackPower, SubType = 11, FirstData = 50
            });

            Assert.AreEqual(0, _service.GetActiveBuffs(_target).Count);
        }

        [TestMethod]
        public async Task ACardTheFileDoesNotHaveIsSkipped()
        {
            RollGives(0);
            _catalog.Setup(c => c.GetCard(It.Is<short>(v => v != StunCardId))).Returns((CardDto?)null);

            await Inflict(Declares(BCardEffect.BuffChanceCausing, 100, 9999));

            Assert.AreEqual(0, _service.GetActiveBuffs(_target).Count);
        }

        [TestMethod]
        public async Task ACardTheSkillGivesItsCasterSkipsTheTarget()
        {
            RollGives(0);
            var forTheCaster = Declares(BCardEffect.BuffChanceCausing, 100, BlessingCardId);
            forTheCaster.AppliesToCaster = true;

            await Inflict(forTheCaster, Declares(BCardEffect.BuffChanceCausing, 100, StunCardId));

            Assert.IsFalse(_service.HasBuff(_target, BlessingCardId));
            Assert.IsTrue(_service.HasBuff(_target, StunCardId));
        }

        [TestMethod]
        public async Task OnlyTheCardsTheSkillGivesItsCasterLandOnTheCaster()
        {
            RollGives(0);
            var forTheCaster = Declares(BCardEffect.BuffChanceCausing, 100, BlessingCardId);
            forTheCaster.AppliesToCaster = true;

            await _service.InflictCasterCardsAsync(_caster,
                new[] { forTheCaster, Declares(BCardEffect.BuffChanceCausing, 100, StunCardId) });

            Assert.IsTrue(_service.HasBuff(_caster, BlessingCardId));
            Assert.IsFalse(_service.HasBuff(_caster, StunCardId));
        }

        [TestMethod]
        public async Task ASelfAndOwnerCardGoesOnTheCaster()
        {
            RollGives(0);
            var selfAndOwner = Declares(BCardEffect.TriggerOnSelfAndOwnerChance, 100, BlessingCardId);
            selfAndOwner.AppliesToCaster = true;

            await _service.InflictCasterCardsAsync(_caster, new[] { selfAndOwner });

            Assert.IsTrue(_service.HasBuff(_caster, BlessingCardId));
        }

        [TestMethod]
        public async Task AMonsterImmuneToDebuffsResistsABadCard()
        {
            RollGives(0);
            _target = Entity(immuneToDebuffs: true);

            await Inflict(Declares(BCardEffect.BuffChanceCausing, 100, StunCardId));

            Assert.AreEqual(0, _service.GetActiveBuffs(_target).Count);
        }

        [TestMethod]
        [DataRow(ElementType.Dark, true)]
        [DataRow(ElementType.Light, false)]
        [DataRow(ElementType.Neutral, false)]
        public async Task ACardThatSilencesTheShadowElementOnlyLandsOnAMonsterThatHasIt(ElementType element, bool lands)
        {
            RollGives(0);
            _catalog.Setup(c => c.GetCardBCards(StunCardId))
                .Returns([Declares(BCardEffect.NoCharacteristicValueDarkElementNullified, 0, 0)]);
            _target = Entity(element: element);

            await Inflict(Declares(BCardEffect.BuffChanceCausing, 100, StunCardId));

            Assert.AreEqual(lands, _service.HasBuff(_target, StunCardId));
        }

        [TestMethod]
        public async Task AMonsterImmuneToDebuffsStillTakesAGoodCard()
        {
            RollGives(0);
            _target = Entity(immuneToDebuffs: true);

            await Inflict(Declares(BCardEffect.BuffChanceCausing, 100, BlessingCardId));

            Assert.IsTrue(_service.HasBuff(_target, BlessingCardId));
        }

        private IAliveEntity WoundedEntity(int hp, int maxHp) =>
            new MonsterComponentBundle(
                _world.Exclusive(w => w.Create(
                    new EntityIdentityComponent(1, VisualType.Monster),
                    new BuffStateComponent(new ConcurrentDictionary<short, BuffInstance>()),
                    new NpcDataComponent(333, 0, 1, 0, 0, 0),
                    new HealthComponent(hp, maxHp, true),
                    new NpcStateComponent { NpcMonster = new NpcMonsterDto() })),
                _world);

        [TestMethod]
        public async Task AMarkOfDeathLandsMoreOftenOnAFoeMissingMostOfItsHp()
        {
            _target = WoundedEntity(20, 100);
            RollGives(70);

            await Inflict(Declares(BCardEffect.InflictByMissingHpChance, 100, StunCardId));

            Assert.AreEqual(1, _service.GetActiveBuffs(_target).Count);
        }

        [TestMethod]
        public async Task AMarkOfDeathMissesAFoeAtFullHp()
        {
            _target = WoundedEntity(100, 100);
            RollGives(0);

            await Inflict(Declares(BCardEffect.InflictByMissingHpChance, 100, StunCardId));

            Assert.AreEqual(0, _service.GetActiveBuffs(_target).Count);
        }

        [TestMethod]
        public async Task TheCurrentHpChanceShrinksAsTheFoeLosesHp()
        {
            _target = WoundedEntity(20, 100);
            RollGives(30);

            await Inflict(Declares(BCardEffect.InflictByCurrentHpChance, 100, StunCardId));

            Assert.AreEqual(0, _service.GetActiveBuffs(_target).Count);
        }

        private async Task KnockDownAsync()
        {
            var knockdown = new CardDto { CardId = 9, Duration = 30, BuffType = BuffType.Bad };
            await _service.ApplyAsync(_target, knockdown,
            [
                new BCardDto { CardId = 9, Type = BCardEffect.MoveMovementImpossible.Type(), SubType = BCardEffect.MoveMovementImpossible.SubType() },
                new BCardDto { CardId = 9, Type = BCardEffect.SpecialAttackNoAttack.Type(), SubType = BCardEffect.SpecialAttackNoAttack.SubType() },
            ], null);
        }

        [TestMethod]
        public async Task ATauntOnAKnockedDownFoeLandsItsKnockdownCard()
        {
            RollGives(0);
            await KnockDownAsync();

            await Inflict(Declares(BCardEffect.TauntSkillTauntWhenKnockdown, 100, StunCardId),
                Declares(BCardEffect.TauntSkillTauntWhenNormal, 100, BlessingCardId));

            Assert.IsTrue(_service.HasBuff(_target, StunCardId));
            Assert.IsFalse(_service.HasBuff(_target, BlessingCardId));
        }

        [TestMethod]
        public async Task ATauntOnAFoeInANormalStateLandsItsOtherCard()
        {
            RollGives(0);

            await Inflict(Declares(BCardEffect.TauntSkillTauntWhenKnockdown, 100, StunCardId),
                Declares(BCardEffect.TauntSkillTauntWhenNormal, 100, BlessingCardId));

            Assert.IsFalse(_service.HasBuff(_target, StunCardId));
            Assert.IsTrue(_service.HasBuff(_target, BlessingCardId));
        }

        [TestMethod]
        public async Task ATauntShowsItsEffectOnTheFoeThenOnTheCaster()
        {
            var world = await TestWorld.CreateAsync();
            var target = world.SpawnMonster();
            var caster = world.SpawnMonster();
            world.Freeze<Mock<IRandomProvider>>().Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(0);

            await world.Create<BuffService>().InflictCardsAsync(target, caster,
                [Declares(BCardEffect.TauntSkillTauntWhenNormal, 100, BlessingCardId)]);

            var shown = target.MapInstance.LastPackets.OfType<EffectPacket>().Where(p => p.Id == 4968).Select(p => p.VisualEntityId).ToArray();
            CollectionAssert.AreEqual(new[] { target.VisualId, caster.VisualId }, shown);
        }


        [TestMethod]
        public async Task ASkillForOneAllyLandsItsCardOnThatAlly()
        {
            RollGives(0);

            await Inflict(Declares(BCardEffect.TriggerOnAllyChance, 100, BlessingCardId));

            Assert.IsTrue(_service.HasBuff(_target, BlessingCardId));
        }

        [TestMethod]
        public async Task APartnerCardSkillLandsTheCardItCauses()
        {
            RollGives(69);

            await Inflict(Declares(BCardEffect.LeonaPassiveSkillOnSpWearCausing, 70, StunCardId));

            Assert.IsTrue(_service.HasBuff(_target, StunCardId));
        }

        [TestMethod]
        public async Task APartnerCardSkillMissesWhenTheRollIsAtItsChance()
        {
            RollGives(70);

            await Inflict(Declares(BCardEffect.LeonaPassiveSkillOnSpWearCausing, 70, StunCardId));

            Assert.IsFalse(_service.HasBuff(_target, StunCardId));
        }

        [TestMethod]
        public async Task APartnerCardSkillRemovesTheCardItNames()
        {
            RollGives(0);
            await Inflict(Declares(BCardEffect.BuffChanceCausing, 100, BlessingCardId));

            await Inflict(Declares(BCardEffect.LeonaPassiveSkillOnSpWearRemoving, 100, BlessingCardId));

            Assert.IsFalse(_service.HasBuff(_target, BlessingCardId));
        }

        [TestMethod]
        public async Task ASpecialistSkillGivesAMonsterItsMonsterCard()
        {
            RollGives(99);

            await Inflict(MonsterAndPlayerCards(StunCardId, BlessingCardId));

            Assert.IsTrue(_service.HasBuff(_target, StunCardId));
            Assert.IsFalse(_service.HasBuff(_target, BlessingCardId));
        }

        private static BCardDto MonsterAndPlayerCards(short monsterCard, short playerCard) => new()
        {
            Type = BCardEffect.SpCardUpgradeMonsterAndPlayerEffect.Type(),
            SubType = BCardEffect.SpCardUpgradeMonsterAndPlayerEffect.SubType(),
            FirstData = monsterCard,
            SecondData = playerCard,
        };

        [TestMethod]
        public async Task TheTargetGetsTheCardWhileTheCasterHoldsTheNamedOne()
        {
            await _service.ApplyAsync(_caster, BlessingCard, new List<BCardDto>(), _caster);

            await Inflict(WhileCasterHolds(BlessingCardId, StunCardId));

            Assert.IsTrue(_service.HasBuff(_target, StunCardId));
        }

        [TestMethod]
        public async Task TheTargetGetsNothingWhenTheCasterLacksTheNamedCard()
        {
            await Inflict(WhileCasterHolds(BlessingCardId, StunCardId));

            Assert.IsFalse(_service.HasBuff(_target, StunCardId));
        }

        [TestMethod]
        public async Task TheCasterNeverGetsTheCardMeantForItsTarget()
        {
            await _service.ApplyAsync(_caster, BlessingCard, new List<BCardDto>(), _caster);

            await _service.InflictCasterCardsAsync(_caster, [WhileCasterHolds(BlessingCardId, StunCardId)]);

            Assert.IsFalse(_service.HasBuff(_caster, StunCardId));
        }

        [TestMethod]
        [DataRow(BCardEffect.AbsorbedSpiritTriggersWhenActive)]
        [DataRow(BCardEffect.AbsorbedSpiritTriggersWhenActiveNegated)]
        [DataRow(BCardEffect.BuffSkillBooster)]
        [DataRow(BCardEffect.TriggerBoundByFullMoonLight)]
        public async Task ACardFollowsTheOneItsBearerAlreadyHolds(BCardEffect effect)
        {
            await _service.ApplyAsync(_target, BlessingCard, new List<BCardDto>(), _caster);

            await Inflict(Declares(effect, BlessingCardId, StunCardId));

            Assert.IsTrue(_service.HasBuff(_target, StunCardId));
        }

        [TestMethod]
        [DataRow(BCardEffect.AbsorbedSpiritTriggersWhenActive)]
        [DataRow(BCardEffect.AbsorbedSpiritTriggersWhenActiveNegated)]
        [DataRow(BCardEffect.BuffSkillBooster)]
        [DataRow(BCardEffect.TriggerBoundByFullMoonLight)]
        public async Task NoCardFollowsWithoutTheOneItNeeds(BCardEffect effect)
        {
            await Inflict(Declares(effect, BlessingCardId, StunCardId));

            Assert.IsFalse(_service.HasBuff(_target, StunCardId));
        }

        [TestMethod]
        public async Task AnAbsorbedSpiritIsSpentOnTheStrongerCard()
        {
            await _service.ApplyAsync(_caster, new CardDto { CardId = Spirit, Duration = 30, BuffType = BuffType.Good },
                new List<BCardDto>(), _caster);

            await ReleaseSpiritAsync();

            Assert.IsTrue(_service.HasBuff(_caster, BlessingCardId));
            Assert.IsFalse(_service.HasBuff(_caster, StunCardId));
            Assert.IsFalse(_service.HasBuff(_caster, Spirit));
        }

        [TestMethod]
        public async Task WithoutAnAbsorbedSpiritTheWeakerCardComes()
        {
            await ReleaseSpiritAsync();

            Assert.IsFalse(_service.HasBuff(_caster, BlessingCardId));
            Assert.IsTrue(_service.HasBuff(_caster, StunCardId));
        }

        [TestMethod]
        public async Task ASkillUsedAgainMovesItsCasterOnToTheNamedCard()
        {
            const short first = 567, second = 568;
            foreach (var card in new[] { new CardDto { CardId = first, GroupId = 647, Level = 1, Duration = 400 }, new CardDto { CardId = second, GroupId = 647, Level = 2, Duration = 400 } })
            {
                _catalog.Setup(c => c.GetCard(card.CardId)).Returns(card);
                _catalog.Setup(c => c.GetCardBCards(card.CardId)).Returns(new List<BCardDto>());
            }

            _catalog.Setup(c => c.GetWeakerCard(second)).Returns(_catalog.Object.GetCard(first));
            var line = Declares(BCardEffect.FearSkillTimesUsed, 1, second);
            line.AppliesToCaster = true;

            await _service.InflictCasterCardsAsync(_caster, [line]);
            Assert.AreEqual((true, false), (_service.HasBuff(_caster, first), _service.HasBuff(_caster, second)));

            await _service.InflictCasterCardsAsync(_caster, [line]);
            Assert.AreEqual((false, true), (_service.HasBuff(_caster, first), _service.HasBuff(_caster, second)));

            await _service.InflictCasterCardsAsync(_caster, [line]);
            Assert.AreEqual((false, true), (_service.HasBuff(_caster, first), _service.HasBuff(_caster, second)));
        }

        private const short Spirit = 10;

        private Task ReleaseSpiritAsync()
        {
            RollGives(99);
            return _service.InflictCasterCardsAsync(_caster,
            [
                BySpirit(BCardEffect.AbsorbedSpiritApplyEffectIfPresent, BlessingCardId),
                BySpirit(BCardEffect.AbsorbedSpiritApplyEffectIfNotPresent, StunCardId),
            ]);
        }

        private static BCardDto BySpirit(BCardEffect effect, short cardId)
        {
            var line = Declares(effect, 100, cardId);
            line.ThirdData = Spirit;
            line.AppliesToCaster = true;
            return line;
        }

        private static BCardDto WhileCasterHolds(short held, short inflicted) => new()
        {
            Type = BCardEffect.ArmourPiercingOnAttackWhileActive.Type(),
            SubType = BCardEffect.ArmourPiercingOnAttackWhileActive.SubType(),
            FirstData = held,
            SecondData = inflicted,
            AppliesToCaster = true,
        };
    }
}
