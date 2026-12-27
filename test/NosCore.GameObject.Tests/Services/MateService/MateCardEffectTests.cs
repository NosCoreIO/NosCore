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
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Ticks;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.KillRewards;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.MateService
{
    [TestClass]
    public class MateCardEffectTests
    {
        private const short CardId = 155;
        private const int BareHp = 156;

        private static readonly SkillDto Skill = new() { SkillVNum = 664, CastId = 2, SkillType = 5, TargetType = 1, Cooldown = 100, MpCost = 5 };

        private TestWorld World;
        private ClientSession _owner;
        private Mate _pet;
        private IBuffService _buffs;

        private MateComponentBundle Pet => _pet.Entity.NotNull();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _owner = await World.CreateSessionAsync();
            World.Freeze<Mock<IBattleService>>()
                .Setup(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>())).ReturnsAsync(true);
            World.Freeze<Mock<ILastingEffectService>>().Setup(l => l.Of(It.IsAny<IAliveEntity>()))
                .Returns(new LastingEffects(GameObject.Services.EquipmentService.EquipmentStats.None, []));
            _buffs = World.UseReal<IBuffService, BuffService>().UseReal<IHeldEffectService, HeldEffectService>()
                .UseReal<IMateVitalityService, MateVitalityService>().Create<IBuffService>();
            _pet = TestMates.Pet(_owner.Character.CharacterId);
            _owner.Character.Mates[_pet.MateTransportId] = _pet;
            await _pet.SpawnAsync(_owner.Character, _owner.Character.MapInstance, 5, 5, World.Create<PartnerSkillCatalog>());
        }

        [TestMethod]
        [DataRow(BCardEffect.RecoveryMaxHpIncreased, 10, 171)]
        [DataRow(BCardEffect.MaxHpmpMaximumHpIncreased, 100, 256)]
        public async Task ACardRaisesAMatesMaximumHp(BCardEffect effect, int value, int maximum)
        {
            await new Spec("A card that raises the maximum HP raises that of a pet, in its bars and its window too")
                .GivenAsync(ThePetHolds_Of_, effect, value)
                .WhenAsync(TheMapTicks)
                .Then(ThePetsMaximumHpShouldBe_, maximum)
                .And(TheOwnerShouldSeeAMaximumOf_, maximum)
                .ExecuteAsync();
        }

        private void ThePetsGearRaisesItsMaximumHpBy_(int points) =>
            World.Freeze<Mock<ILastingEffectService>>().Setup(l => l.Of(It.IsAny<IAliveEntity>())).Returns(new LastingEffects(
                GameObject.Services.EquipmentService.EquipmentStats.None with
                {
                    BCards = [new BCardDto
                    {
                        Type = BCardEffect.MaxHpmpMaximumHpIncreased.Type(), SubType = BCardEffect.MaxHpmpMaximumHpIncreased.SubType(),
                        FirstData = points
                    }]
                }, []));

        [TestMethod]
        public async Task ALevelGainedUnderACardRefillsToTheRaisedMaximum()
        {
            await new Spec("A pet that gains a level under a card that raises its maximum HP is full, and stays so")
                .GivenAsync(ThePetHolds_Of_, BCardEffect.MaxHpmpMaximumHpIncreased, 100)
                .When(ThePetGainsALevel)
                .AndAsync(TheMapTicks)
                .Then(ThePetShouldBeFullWith_MoreThanItsOwn, 100)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GearThatRaisesTheMaximumHpDoesSoForTheMateWearingIt()
        {
            await new Spec("A mate whose gear raises the maximum HP has more, and is full with it after a level gained")
                .Given(ThePetsGearRaisesItsMaximumHpBy_, 100)
                .WhenAsync(TheMapTicks)
                .Then(ThePetsMaximumHpShouldBe_, BareHp + 100)
                .When(ThePetGainsALevel)
                .Then(ThePetShouldBeFullWith_MoreThanItsOwn, 100)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALevelLostUnderACardKeepsWhatTheRaisedMaximumHolds()
        {
            await new Spec("A pet that loses a level under such a card keeps the HP its raised maximum still holds")
                .GivenAsync(ThePetHolds_Of_, BCardEffect.MaxHpmpMaximumHpIncreased, 100)
                .AndAsync(TheMapTicks)
                .And(ThePetIsHealedToItsMaximum)
                .When(ThePetIsFittedToItsLevel)
                .Then(ThePetShouldBeFullWith_MoreThanItsOwn, 100)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMaximumFallsBackWithTheCard()
        {
            await new Spec("When the card ends the pet is back at its own maximum, with no more HP than that")
                .GivenAsync(ThePetHolds_Of_, BCardEffect.RecoveryMaxHpIncreased, 10)
                .AndAsync(TheMapTicks)
                .And(ThePetIsHealedToItsMaximum)
                .AndAsync(TheCardEnds)
                .WhenAsync(TheMapTicks)
                .Then(ThePetsMaximumHpShouldBe_, BareHp)
                .And(ThePetShouldHave_Hp, BareHp)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(BCardEffect.MoraleSkillCooldownDecreased, 20, 8)]
        [DataRow(BCardEffect.MoraleSkillCooldownIncreased, 50, 15)]
        [DataRow(BCardEffect.MoraleSkillCooldownDecreased, 95, 2)]
        public async Task ACardChangesAMatesSkillCooldown(BCardEffect effect, int percent, int seconds)
        {
            await new Spec("A card that shortens or lengthens cooldowns does it for a pet's skills, down to a fifth at most")
                .GivenAsync(ThePetHolds_Of_, effect, percent)
                .WhenAsync(ThePetUsesItsSkill)
                .Then(TheSkillShouldBeReadyAfter_Seconds, seconds)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillThatShortensCooldownsKeepsItsOwn()
        {
            await new Spec("The skill that gives a card shortening cooldowns waits its own cooldown in full")
                .Given(ItsSkillGivesACardOf_Percent, 50)
                .WhenAsync(ThePetUsesItsSkill)
                .Then(TheSkillShouldBeReadyAfter_Seconds, 10)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(BCardEffect.CastingManaForSkillsDecreased, 20, 4)]
        [DataRow(BCardEffect.CastingManaForSkillsIncreased, 40, 7)]
        [DataRow(BCardEffect.SummonedMonsterAttackNoHpMpConsumption, 0, 0)]
        public async Task ACardChangesTheMpAMatesSkillCosts(BCardEffect effect, int percent, int cost)
        {
            await new Spec("A card that changes what skills cost does it for a pet's skills")
                .GivenAsync(ThePetHolds_Of_, effect, percent)
                .WhenAsync(ThePetUsesItsSkill)
                .Then(ThePetShouldHaveSpent_Mp, cost)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheOwnerSeesAMatesHpFallToAPoison()
        {
            await new Spec("The bar of a pet that loses HP to a card moves for its owner")
                .GivenAsync(ThePetHolds_Of_, BCardEffect.HealingBurningAndCastingDecreaseHp, 10)
                .WhenAsync(TheCardStrikesOnce)
                .Then(ThePetShouldHave_Hp, BareHp - 10)
                .And(TheOwnerShouldSeeThePetsHp)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(BCardEffect.ItemIncreaseEarnedGold, true, 60)]
        [DataRow(BCardEffect.ItemIncreaseEarnedGoldNegated, true, -60)]
        [DataRow(BCardEffect.ItemIncreaseEarnedGold, false, 0)]
        public async Task AMatesGoldCardCountsForItsOwner(BCardEffect effect, bool withItsOwner, int bonus)
        {
            await new Spec("Gold is the owner's, so a pet or partner that holds a card for earned gold raises what its owner earns while it is out")
                .GivenAsync(ThePetHolds_Of_, effect, 60)
                .And(ThePetIsWithItsOwner_, withItsOwner)
                .Then(TheOwnerShouldEarn_MoreOn100Gold, bonus)
                .ExecuteAsync();
        }

        private void ThePetIsWithItsOwner_(bool with) => _pet.IsTeamMember = with;

        private void TheOwnerShouldEarn_MoreOn100Gold(int bonus) =>
            Assert.AreEqual(bonus, World.Create<LootBonusService>().GoldBonus(_owner.Character, 100));

        private Task ThePetHolds_Of_(BCardEffect effect, int value) => _buffs.ApplyAsync(Pet, new CardDto { CardId = CardId, Duration = 600 },
            [new BCardDto { CardId = CardId, Type = effect.Type(), SubType = effect.SubType(), FirstData = value, ThirdData = effect == BCardEffect.HealingBurningAndCastingDecreaseHp ? 1 : 0 }], _owner.Character);

        private void ItsSkillGivesACardOf_Percent(int percent) => World.Freeze<Mock<IBattleService>>()
            .Setup(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()))
            .Returns(async () =>
            {
                await ThePetHolds_Of_(BCardEffect.MoraleSkillCooldownDecreased, percent);
                return true;
            });

        private Task TheCardEnds() => _buffs.RemoveAsync(Pet, CardId);

        private Task TheMapTicks()
        {
            _owner.LastPackets.Clear();
            return World.Create<MateUpkeepTick>().TickAsync(_owner.Character.MapInstance, World.Clock.GetCurrentInstant());
        }

        private Task TheCardStrikesOnce()
        {
            _owner.LastPackets.Clear();
            World.Clock.Advance(Duration.FromSeconds(2));
            return _buffs.TickAsync(Pet);
        }

        private void ThePetGainsALevel()
        {
            _pet.Level++;
            _pet.RefillAfterLevelUp();
        }

        private void ThePetIsFittedToItsLevel() => _pet.FitToLevel();

        private void ThePetShouldBeFullWith_MoreThanItsOwn(int more)
        {
            Assert.AreEqual(_pet.MaxHp + more, Pet.MaxHp);
            Assert.AreEqual(Pet.MaxHp, Pet.Hp);
        }

        private void ThePetIsHealedToItsMaximum() => _pet.Refill();

        private async Task ThePetUsesItsSkill() =>
            Assert.IsTrue(await World.Create<MateSkillCastService>().CastAsync(_owner.Character, _pet, Skill, 0, Pet));

        private void ThePetsMaximumHpShouldBe_(int maximum) => Assert.AreEqual(maximum, Pet.MaxHp);

        private void TheOwnerShouldSeeAMaximumOf_(int maximum) =>
            Assert.AreEqual(maximum, _owner.LastPackets.OfType<ScpPacket>().Single().MaxHp);

        private void ThePetShouldHave_Hp(int hp) => Assert.AreEqual(hp, Pet.Hp);

        private void ThePetShouldHaveSpent_Mp(int cost) => Assert.AreEqual(10 - cost, Pet.Mp);

        private void TheSkillShouldBeReadyAfter_Seconds(int seconds) =>
            Assert.AreEqual(World.Clock.GetCurrentInstant() + Duration.FromSeconds(seconds), Pet.NextUsableAt[Skill.SkillVNum]);

        private void TheOwnerShouldSeeThePetsHp() =>
            Assert.AreEqual(Pet.Hp, _owner.LastPackets.OfType<PstPacket>().Single().HpLoad);
    }
}
