//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class CooldownCardTests
    {
        private const short OpportunityToAttack = 703;

        private TestWorld World;
        private ClientSession Session;
        private BuffService Buffs;
        private readonly SkillDto Dto = new() { SkillVNum = 1, CastId = 3, Cooldown = 100 };
        private readonly CharacterSkill Skill;

        public CooldownCardTests() => Skill = new CharacterSkill { SkillVNum = 1, Skill = Dto };
        private SkillCastRefusal Refusal;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.Freeze<Mock<IEquipmentStatsService>>()
                .Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            Session = await World.CreateSessionAsync();
            Session.Character.Level = 50;
            Buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(Buffs);
        }

        [TestMethod]
        public async Task AResetCardLetsTheAttackBeCastAgainAtOnce()
        {
            await new Spec("A card resetting attack cooldowns lets the attack be cast again at once")
                .GivenAsync(TheCharacterHolds_, Card(BCardEffect.AttackSkillCooldownResetChance, 20))
                .And(TheRollIs_, 19)
                .And(TheSkillIsA_, SkillKind.Attack)
                .WhenAsync(CastingTheSkillAndCheckingItAgainAsync)
                .Then(TheSkillShouldBe_, SkillCastRefusal.None)
                .And(TheClientShouldBeToldTheSkillIsReady)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedRollKeepsTheCooldown()
        {
            await new Spec("A failed roll keeps the attack's cooldown")
                .GivenAsync(TheCharacterHolds_, Card(BCardEffect.AttackSkillCooldownResetChance, 20))
                .And(TheRollIs_, 20)
                .And(TheSkillIsA_, SkillKind.Attack)
                .WhenAsync(CastingTheSkillAndCheckingItAgainAsync)
                .Then(TheSkillShouldBe_, SkillCastRefusal.OnCooldown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ResetCardsAddUpToEightyPercentAtMost()
        {
            await new Spec("Cards resetting cooldowns add up to a chance of 80% at most")
                .GivenAsync(TheCharacterHolds_, Card(BCardEffect.AttackSkillCooldownResetChance, 95))
                .And(TheRollIs_, 80)
                .And(TheSkillIsA_, SkillKind.Attack)
                .WhenAsync(CastingTheSkillAndCheckingItAgainAsync)
                .Then(TheSkillShouldBe_, SkillCastRefusal.OnCooldown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheResetOnlyCountsForAttacks()
        {
            await new Spec("A support skill keeps its cooldown under the reset card")
                .GivenAsync(TheCharacterHolds_, Card(BCardEffect.AttackSkillCooldownResetChance, 100))
                .And(TheRollIs_, 0)
                .And(TheSkillIsA_, SkillKind.Support)
                .WhenAsync(CastingTheSkillAndCheckingItAgainAsync)
                .Then(TheSkillShouldBe_, SkillCastRefusal.OnCooldown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACooldownFreeCardLetsAnySkillBeCastAgainAtOnce()
        {
            await new Spec("A card granting uses without cooldown lets a support skill be cast again at once")
                .GivenAsync(TheCharacterHolds_, Card(BCardEffect.UsesWithoutCooldown, 2))
                .And(TheSkillIsA_, SkillKind.Support)
                .WhenAsync(CastingTheSkillAndCheckingItAgainAsync)
                .Then(TheSkillShouldBe_, SkillCastRefusal.None)
                .And(TheClientShouldBeToldTheSkillIsReady)
                .And(TheCooldownFreeCardShouldStillBeHeld_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACooldownFreeCastStillCountsAsTheLastSkillUse()
        {
            await new Spec("A cast without cooldown still marks when the character last used a skill")
                .GivenAsync(TheCharacterHolds_, Card(BCardEffect.UsesWithoutCooldown, 2))
                .And(TheSkillIsA_, SkillKind.Support)
                .WhenAsync(CastingTheSkillAndCheckingItAgainAsync)
                .Then(TheLastSkillUseShouldBeASecondAgo)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastCooldownFreeUseEndsTheCard()
        {
            await new Spec("The last use without cooldown ends the card and the next cast waits again")
                .GivenAsync(TheCharacterHolds_, Card(BCardEffect.UsesWithoutCooldown, 1))
                .And(TheSkillIsA_, SkillKind.Attack)
                .AndAsync(CastingTheSkillAndCheckingItAgainAsync)
                .WhenAsync(CastingTheSkillAndCheckingItAgainAsync)
                .Then(TheSkillShouldBe_, SkillCastRefusal.OnCooldown)
                .And(TheCooldownFreeCardShouldStillBeHeld_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThreeUsesWithoutCooldownLastThreeCasts()
        {
            await new Spec("Three uses without cooldown skip three cooldowns and the fourth cast waits")
                .GivenAsync(TheCharacterHolds_, Card(BCardEffect.UsesWithoutCooldown, 3))
                .And(TheSkillIsA_, SkillKind.Attack)
                .AndAsync(CastingTheSkillAndCheckingItAgainAsync)
                .AndAsync(CastingTheSkillAndCheckingItAgainAsync)
                .AndAsync(CastingTheSkillAndCheckingItAgainAsync)
                .WhenAsync(CastingTheSkillAndCheckingItAgainAsync)
                .Then(TheSkillShouldBe_, SkillCastRefusal.OnCooldown)
                .And(TheCooldownFreeCardShouldStillBeHeld_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSkillGrantingTheUsesDoesNotSpendOne()
        {
            await new Spec("The skill that grants uses without cooldown keeps its own cooldown and spends none")
                .GivenAsync(TheCharacterHolds_, Card(BCardEffect.UsesWithoutCooldown, 1))
                .And(TheSkillIsA_, SkillKind.Support)
                .And(TheSkillGrantsTheCooldownFreeCard)
                .WhenAsync(CastingTheSkillAndCheckingItAgainAsync)
                .Then(TheSkillShouldBe_, SkillCastRefusal.OnCooldown)
                .And(TheCooldownFreeCardShouldStillBeHeld_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CooldownDecreaseStopsAtEightyPercent()
        {
            await new Spec("Cooldown decrease cards take off at most 80% of a cooldown")
                .GivenAsync(TheCharacterHolds_, Card(BCardEffect.MoraleSkillCooldownDecreased, 60))
                .AndAsync(TheCharacterHolds_, Card(BCardEffect.MoraleSkillCooldownDecreased, 50))
                .When(TheSkillIsA_, SkillKind.Attack)
                .Then(ATenSecondCooldownShouldLast_Seconds, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CooldownDecreaseBelowTheCapApplies()
        {
            await new Spec("A cooldown decrease under 80% applies as it is")
                .GivenAsync(TheCharacterHolds_, Card(BCardEffect.MoraleSkillCooldownDecreased, 30))
                .When(TheSkillIsA_, SkillKind.Attack)
                .Then(ATenSecondCooldownShouldLast_Seconds, 7)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(BCardEffect.MoraleSkillCooldownDecreased, 10)]
        [DataRow(BCardEffect.MoraleSkillCooldownIncreased, 13)]
        public async Task AFixedCooldownIsNeverShortenedButCanBeLengthened(BCardEffect effect, int seconds)
        {
            await new Spec("A skill whose cooldown cannot be reduced keeps it, and still waits longer under a card that slows it")
                .Given(TheSkillHasAFixedCooldown)
                .AndAsync(TheCharacterHolds_, Card(effect, 30))
                .Then(ATenSecondCooldownShouldLast_Seconds, seconds)
                .ExecuteAsync();
        }

        private void TheSkillHasAFixedCooldown() =>
            World.Freeze<Mock<INpcCombatCatalog>>().Setup(c => c.GetSkillBCards(Dto.SkillVNum)).Returns(
                [Card(BCardEffect.SpecialDamageAndExplosionsCooldownNotReducible, 0)]);

        [TestMethod]
        public async Task AnUpgradeCanResetTheCooldownOfTheSkillItStrengthens()
        {
            await new Spec("A learned upgrade that names its base skill can clear that skill's cooldown on a cast")
                .Given(TheSkillIsA_, SkillKind.Attack)
                .And(TheCharacterKnowsAnUpgradeResettingTheSkill_Percent, 50)
                .And(TheRollIs_, 49)
                .WhenAsync(CastingTheSkillAndCheckingItAgainAsync)
                .Then(TheSkillShouldBe_, SkillCastRefusal.None)
                .And(TheClientShouldBeToldTheSkillIsReady)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUpgradeResetMissesOnAHighRoll()
        {
            await new Spec("A roll above the upgrade's chance keeps the cooldown")
                .Given(TheSkillIsA_, SkillKind.Attack)
                .And(TheCharacterKnowsAnUpgradeResettingTheSkill_Percent, 50)
                .And(TheRollIs_, 50)
                .WhenAsync(CastingTheSkillAndCheckingItAgainAsync)
                .Then(TheSkillShouldBe_, SkillCastRefusal.OnCooldown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheOtherSideOfTheResetLineAlsoClearsTheNamedCooldown()
        {
            await new Spec("A skill carrying the second side of the reset line can clear the cooldown it names")
                .Given(TheSkillIsA_, SkillKind.Support)
                .And(TheSkillCarriesTheOtherSideOfTheResetLine_Percent, 10)
                .And(TheRollIs_, 9)
                .WhenAsync(CastingTheSkillAndCheckingItAgainAsync)
                .Then(TheSkillShouldBe_, SkillCastRefusal.None)
                .And(TheClientShouldBeToldTheSkillIsReady)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow((short)0, SkillCastRefusal.OnCooldown)]
        [DataRow(OpportunityToAttack, SkillCastRefusal.None)]
        public async Task AResetThatWaitsForACardOnlyCountsWhileItIsHeld(short heldCard, SkillCastRefusal expected)
        {
            await new Spec("A skill whose reset waits for a card is ready again at once only while its caster holds that card")
                .Given(TheSkillIsA_, SkillKind.Attack)
                .And(TheSkillIsReadyAgainWhileHolding_, OpportunityToAttack)
                .AndAsync(TheCasterHoldsCard_, heldCard)
                .And(TheRollIs_, 0)
                .WhenAsync(CastingTheSkillAndCheckingItAgainAsync)
                .Then(TheSkillShouldBe_, expected)
                .ExecuteAsync();
        }

        private void TheSkillIsReadyAgainWhileHolding_(short cardId)
        {
            Session.Character.Skills[Dto.SkillVNum] = Skill;
            World.Freeze<Mock<INpcCombatCatalog>>().Setup(c => c.GetSkillBCards(Dto.SkillVNum)).Returns(
            [
                new BCardDto
                {
                    Type = BCardEffect.SkillCooldownResetChance.Type(), SubType = BCardEffect.SkillCooldownResetChance.SubType(),
                    SkillVNum = Dto.SkillVNum, FirstData = 100, SecondData = Dto.SkillVNum, ThirdData = cardId,
                },
            ]);
        }

        private void TheSkillCarriesTheOtherSideOfTheResetLine_Percent(int percent)
        {
            Session.Character.Skills[Dto.SkillVNum] = Skill;
            World.Freeze<Mock<INpcCombatCatalog>>().Setup(c => c.GetSkillBCards(Dto.SkillVNum)).Returns(
            [
                new BCardDto
                {
                    Type = BCardEffect.SkillCooldownResetChanceNegated.Type(),
                    SubType = BCardEffect.SkillCooldownResetChanceNegated.SubType(),
                    FirstData = percent, SecondData = Dto.SkillVNum,
                },
            ]);
        }

        private void TheCharacterKnowsAnUpgradeResettingTheSkill_Percent(int percent)
        {
            var upgrade = new SkillDto { SkillVNum = 2, CastId = 3, UpgradeSkill = Dto.SkillVNum, SkillType = 2 };
            Session.Character.Skills[Dto.SkillVNum] = Skill;
            Session.Character.Skills[upgrade.SkillVNum] = new CharacterSkill { SkillVNum = upgrade.SkillVNum, Skill = upgrade };
            World.Freeze<Mock<INpcCombatCatalog>>().Setup(c => c.GetSkillBCards(upgrade.SkillVNum)).Returns(
            [
                new BCardDto
                {
                    Type = BCardEffect.SkillCooldownResetChance.Type(), SubType = BCardEffect.SkillCooldownResetChance.SubType(),
                    FirstData = percent, SecondData = Dto.SkillVNum,
                },
            ]);
        }

        [TestMethod]
        [DataRow((short)0, SkillCastRefusal.MissingBuff)]
        [DataRow((short)1463, SkillCastRefusal.MissingBuff)]
        [DataRow((short)1464, SkillCastRefusal.None)]
        [DataRow((short)1465, SkillCastRefusal.None)]
        public async Task ASkillNeedingABuffLevelIsRefusedBelowIt(short heldCard, SkillCastRefusal expected)
        {
            await new Spec("A skill that needs a card of some level casts only while the caster holds that card or a higher one of its group")
                .Given(TheSkillNeedsCard_, (short)1464)
                .AndAsync(TheCasterHoldsCard_, heldCard)
                .When(CheckingTheSkill)
                .Then(TheSkillShouldBe_, expected)
                .ExecuteAsync();
        }

        private void TheSkillNeedsCard_(short cardId)
        {
            var cards = World.Freeze<Mock<ICardCatalog>>();
            for (short level = 10; level <= 12; level++)
            {
                var card = new CardDto { CardId = (short)(1453 + level), GroupId = 1463, Level = (byte)level, Duration = 600 };
                cards.Setup(c => c.GetCard(card.CardId)).Returns(card);
            }

            Buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(Buffs);
            World.Freeze<Mock<INpcCombatCatalog>>().Setup(c => c.GetSkillBCards(Dto.SkillVNum)).Returns(
            [
                new BCardDto
                {
                    Type = BCardEffect.RequiresBuffLevel.Type(), SubType = BCardEffect.RequiresBuffLevel.SubType(),
                    FirstData = cardId,
                },
            ]);
        }

        private Task TheCasterHoldsCard_(short cardId) => cardId == 0
            ? Task.CompletedTask
            : Buffs.ApplyAsync(Session.Character, new CardDto { CardId = cardId, Duration = 600 }, [], null);

        private void CheckingTheSkill() =>
            Refusal = World.Create<SkillCastService>().Check(Session.Character, Skill, out _);

        private static BCardDto Card(BCardEffect effect, int value) => new()
        {
            Type = effect.Type(), SubType = effect.SubType(), FirstData = value,
        };

        private Task TheCharacterHolds_(BCardDto bCard) =>
            Buffs.ApplyAsync(Session.Character, new CardDto { CardId = (short)(10 + (int)bCard.Type * 100 + bCard.SubType + bCard.FirstData), Duration = 600 },
                [bCard], null);

        private void TheRollIs_(int roll) =>
            World.Random.Setup(r => r.Next(0, 100)).Returns(roll);

        private void TheSkillIsA_(SkillKind kind)
        {
            Dto.Kind = kind;
            Skill.CharacterId = Session.Character.CharacterId;
        }

        private void TheSkillGrantsTheCooldownFreeCard()
        {
            var cardId = (short)(10 + (int)BCardEffect.UsesWithoutCooldown.Type() * 100 + BCardEffect.UsesWithoutCooldown.SubType() + 1);
            World.Freeze<Mock<INpcCombatCatalog>>().Setup(c => c.GetSkillBCards(Dto.SkillVNum)).Returns(
            [
                new BCardDto
                {
                    Type = BCardEffect.BuffChanceCausing.Type(), SubType = BCardEffect.BuffChanceCausing.SubType(),
                    FirstData = 100, SecondData = cardId,
                },
            ]);
        }

        private async Task CastingTheSkillAndCheckingItAgainAsync()
        {
            var casts = World.Create<SkillCastService>();
            await casts.SpendAsync(Session.Character, Skill, 0);
            World.Clock.Advance(Duration.FromSeconds(1));
            Refusal = casts.Check(Session.Character, Skill, out _);
        }

        private void TheCooldownFreeCardShouldStillBeHeld_(bool held) =>
            Assert.AreEqual(held, Buffs.HasEffect(Session.Character, BCardEffect.UsesWithoutCooldown));

        private void TheLastSkillUseShouldBeASecondAgo() =>
            Assert.AreEqual(World.Clock.GetCurrentInstant() - Duration.FromSeconds(1), Session.Character.LastSkillUse);

        private void TheSkillShouldBe_(SkillCastRefusal refusal) => Assert.AreEqual(refusal, Refusal);

        private void TheClientShouldBeToldTheSkillIsReady() =>
            Assert.IsTrue(Session.Character.PendingResets.TryGetValue(3, out var readyAt)
                          && readyAt <= World.Clock.GetCurrentInstant());

        private void ATenSecondCooldownShouldLast_Seconds(int seconds) =>
            Assert.AreEqual(Duration.FromSeconds(seconds), World.Create<SkillCastService>().Cooldown(Session.Character, Dto.SkillVNum, Dto.Cooldown, Dto.Type, Dto.CastId));
    }
}
