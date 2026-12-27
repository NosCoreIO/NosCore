//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using System;
using NosCore.GameObject.Ecs;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Arch.Core;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Tests.Shared;
using Moq;
using NosCore.Algorithm.PartnerSkillMultiplierService;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.SkillService;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.ShopService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class SkillResolverTests
    {
        private INpcCombatCatalog _catalog;
        private Mock<ICardCatalog> _cards;
        private IReadOnlyDictionary<short, SkillDto> _skills;

        [TestInitialize]
        public void Setup()
        {
            _skills = new Dictionary<short, SkillDto>
            {
                [100] = new SkillDto { SkillVNum = 100, CastId = 1, UpgradeSkill = 0, Cooldown = 50, HitType = (byte)TargetHitType.SingleTargetHit, SkillType = 1 },
                [200] = new SkillDto { SkillVNum = 200, CastId = 2, UpgradeSkill = 0, Cooldown = 50, HitType = (byte)TargetHitType.AoeTargetHit, SkillType = 1 },
            };
            _catalog = new NpcCombatCatalog(new(), new(), new(), new(), new());
            _cards = new Mock<ICardCatalog>();
            _cards.Setup(c => c.GetCard(It.IsAny<short>())).Returns<short>(id => new CardDto { CardId = id, GroupId = (short)(id / 10) });
        }

        private static async Task<PlayerComponentBundle> NewCharacterAsync() =>
            (await (await TestWorld.CreateAsync()).CreateSessionAsync()).Character;

        [TestMethod]
        public void AMonstersBasicAttackIsNotItsSkillThatSharesCastIdZero()
        {
            var skills = new Dictionary<short, SkillDto>(_skills) { [300] = new SkillDto { SkillVNum = 300, CastId = 0, Cooldown = 400, SkillType = 1 } };
            var catalog = new NpcCombatCatalog(new() { new NpcMonsterSkillDto { NpcMonsterVNum = 111, SkillVNum = 300, Rate = 100 } }, new(), new(), new(), new());
            var monster = new Mock<INonPlayableEntity>();
            monster.Setup(m => m.NpcMonster).Returns(new NpcMonsterDto { NpcMonsterVNum = 111, BasicCooldown = 20 });
            var resolver = new SkillResolver(new NosCore.GameObject.Services.SkillService.SkillCatalog(skills.Values.ToList()), catalog, _cards.Object, new PartnerSkillMultiplierService());

            Assert.AreEqual((short?)300, resolver.Resolve(monster.Object, 0)?.SkillVnum);
            Assert.AreEqual((short?)0, resolver.ResolveBasic(monster.Object)?.SkillVnum);
        }

        [TestMethod]
        [DataRow(true, true)]
        [DataRow(false, false)]
        public void OnlyAProvokingCardOfTheCasterProvokes(bool appliesToCaster, bool expected)
        {
            const short provocation = 468;
            var line = Causes(100, provocation, 100);
            line.AppliesToCaster = appliesToCaster;
            _cards.Setup(c => c.GetCardBCards(provocation)).Returns(
            [
                new BCardDto
                {
                    Type = BCardEffect.FocusEnemyAttentionSkillFocusEnemyAttention.Type(),
                    SubType = BCardEffect.FocusEnemyAttentionSkillFocusEnemyAttention.SubType(),
                },
            ]);
            var catalog = new NpcCombatCatalog(new(), new(), [line], new(), new());
            var resolver = new SkillResolver(new NosCore.GameObject.Services.SkillService.SkillCatalog(_skills.Values.ToList()), catalog, _cards.Object, new PartnerSkillMultiplierService());

            Assert.AreEqual(expected, resolver.Describe(_skills[100], default).ProvokesTargets);
        }

        private const short FireballVnum = 1028;

        private SkillResolver ResolverWithAFireballThatParalyses() => new(
            new NosCore.GameObject.Services.SkillService.SkillCatalog([new SkillDto { SkillVNum = FireballVnum, CastId = 0, Cooldown = 50, Range = 9, Effect = 1029, AttackAnimation = 12, SkillType = 1 }]),
            new NpcCombatCatalog(new(), new(), [Causes(FireballVnum, 194, 80)], [], []),
            _cards.Object, new PartnerSkillMultiplierService());

        private static INonPlayableEntity AFireVampie()
        {
            var monster = new Mock<INonPlayableEntity>();
            monster.Setup(m => m.NpcMonster).Returns(new NpcMonsterDto
            {
                NpcMonsterVNum = 58, BasicSkill = FireballVnum, BasicCooldown = 12, BasicRange = 4, AttackClass = 2
            });
            return monster.Object;
        }

        [TestMethod]
        public void AMonstersBasicAttackOnlyPlaysTheEffectThatSharesASkillsNumber()
        {
            var basic = ResolverWithAFireballThatParalyses().ResolveBasic(AFireVampie());

            Assert.IsNotNull(basic);
            Assert.AreEqual((short)0, basic.SkillVnum);
            Assert.AreEqual(FireballVnum, basic.Effect);
            Assert.AreEqual((short)11, basic.AttackAnimation);
            Assert.AreEqual((short)12, basic.Cooldown);
            Assert.AreEqual((byte)4, basic.Range);
            Assert.AreEqual(0, basic.BCards.Count);
        }

        private const short RuthlessAxeAttack = 1235;
        private const short HeavyBleedingF = 2028;
        private const short Blackout = 28;

        private SkillResolver ResolverWithRuthlessAxeAttack() => new(
            new NosCore.GameObject.Services.SkillService.SkillCatalog([new SkillDto { SkillVNum = RuthlessAxeAttack, CastId = 0, SkillType = 5 }]),
            new NpcCombatCatalog(new(), new(), [Causes(RuthlessAxeAttack, HeavyBleedingF, 80), Causes(RuthlessAxeAttack, Blackout, 20), LevelScaled(MeleeAttack(RuthlessAxeAttack, 75))], [], []),
            _cards.Object, new PartnerSkillMultiplierService());

        [TestMethod]
        public void APartnerSkillAtRankBCausesTheBCardOfItsFamily()
        {
            var skill = ResolverWithRuthlessAxeAttack().Describe(new SkillDto { SkillVNum = RuthlessAxeAttack, SkillType = 5 }, SpPartnerRank.B);

            CollectionAssert.AreEqual(new[] { HeavyBleedingF + 4, (int)Blackout }, skill.BCards.Take(2).Select(b => b.SecondData).ToArray());
            Assert.AreEqual(80, skill.BCards[0].FirstData);
        }

        [TestMethod]
        public void APartnerSkillAtRankFCausesTheCardItNames()
        {
            var skill = ResolverWithRuthlessAxeAttack().Describe(new SkillDto { SkillVNum = RuthlessAxeAttack, SkillType = 5 }, SpPartnerRank.F);

            CollectionAssert.AreEqual(new[] { (int)HeavyBleedingF, Blackout }, skill.BCards.Take(2).Select(b => b.SecondData).ToArray());
        }

        [TestMethod]
        public void ASkillWithoutAPartnerRankCausesTheCardItNames()
        {
            var skill = ResolverWithRuthlessAxeAttack().Describe(new SkillDto { SkillVNum = RuthlessAxeAttack, SkillType = 5 }, SpPartnerRank.NotIdentifiedYet);

            CollectionAssert.AreEqual(new[] { (int)HeavyBleedingF, Blackout }, skill.BCards.Take(2).Select(b => b.SecondData).ToArray());
        }

        private const short BloodSucking = 1880;
        private const short BloodSuckingF = 3063;
        private const short SummonedMonster = 2558;

        private SkillResolver ResolverWithBloodSucking() => new(
            new NosCore.GameObject.Services.SkillService.SkillCatalog([new SkillDto { SkillVNum = BloodSucking, CastId = 0, SkillType = 5 }]),
            new NpcCombatCatalog(new(), new(), [
                new BCardDto { SkillVNum = BloodSucking, Type = BCardType.CardType.OwnerTriggersAndRaidRewards, SubType = 11, FirstData = 100, SecondData = BloodSuckingF },
                new BCardDto { SkillVNum = BloodSucking, Type = BCardType.CardType.Summons, SubType = 21, FirstData = 1, SecondData = SummonedMonster },
            ], [], []),
            _cards.Object, new PartnerSkillMultiplierService());

        [TestMethod]
        public void APartnerSkillAtRankSPicksTheRankedCardOfEveryCardValuedEffect()
        {
            var skill = ResolverWithBloodSucking().Describe(new SkillDto { SkillVNum = BloodSucking, SkillType = 5 }, SpPartnerRank.S);

            Assert.AreEqual(BloodSuckingF + 6, skill.BCards[0].SecondData);
        }

        [TestMethod]
        public void APartnerSkillsRankDoesNotShiftAMonsterItSummons()
        {
            var skill = ResolverWithBloodSucking().Describe(new SkillDto { SkillVNum = BloodSucking, SkillType = 5 }, SpPartnerRank.S);

            Assert.AreEqual(SummonedMonster, skill.BCards[1].SecondData);
        }

        [TestMethod]
        [DataRow(SpPartnerRank.F, 22)]
        [DataRow(SpPartnerRank.E, 37)]
        [DataRow(SpPartnerRank.C, 75)]
        [DataRow(SpPartnerRank.S, 187)]
        public void APartnerSkillsLevelScaledValueScalesWithItsRank(SpPartnerRank rank, int attack)
        {
            var skill = ResolverWithRuthlessAxeAttack().Describe(new SkillDto { SkillVNum = RuthlessAxeAttack, SkillType = 5 }, rank);

            Assert.AreEqual(attack, skill.BCards[2].FirstData);
            Assert.IsFalse(skill.BCards[2].IsLevelScaled);
        }

        [TestMethod]
        public void ASkillWithoutAPartnerRankKeepsItsLevelScaledValue()
        {
            var skill = ResolverWithRuthlessAxeAttack().Describe(new SkillDto { SkillVNum = RuthlessAxeAttack, SkillType = 5 }, SpPartnerRank.NotIdentifiedYet);

            Assert.AreEqual(75, skill.BCards[2].FirstData);
            Assert.IsTrue(skill.BCards[2].IsLevelScaled);
        }

        [TestMethod]
        public void APartnerSkillsLevelScaledSecondValueScalesWithItsRank()
        {
            const short immortality = 1239;
            var leech = new BCardDto
            {
                SkillVNum = immortality, Type = BCardType.CardType.DrainAndSteal, SubType = 32,
                FirstData = 80, SecondData = 1500, IsSecondLevelScaled = true,
            };
            var resolver = new SkillResolver(
                new NosCore.GameObject.Services.SkillService.SkillCatalog([new SkillDto { SkillVNum = immortality, SkillType = 5 }]),
                new NpcCombatCatalog(new(), new(), [leech], [], []), _cards.Object, new PartnerSkillMultiplierService());

            var scaled = resolver.Describe(new SkillDto { SkillVNum = immortality, SkillType = 5 }, SpPartnerRank.S).BCards.Single();

            Assert.AreEqual(80, scaled.FirstData);
            Assert.AreEqual(3750, scaled.SecondData);
            Assert.IsFalse(scaled.IsSecondLevelScaled);
        }

        private static BCardDto LevelScaled(BCardDto bCard)
        {
            bCard.IsLevelScaled = true;
            return bCard;
        }

        [TestMethod]
        public void AMonsterWithoutSkillsFallsBackToItsBasicAttackNotToTheSkillItsEffectNames()
        {
            var resolved = ResolverWithAFireballThatParalyses().Resolve(AFireVampie(), 0);

            Assert.AreEqual((short?)0, resolved?.SkillVnum);
            Assert.AreEqual(0, resolved?.BCards.Count);
        }

        [TestMethod]
        public async Task APetsBasicAttackIsItsOwnHitNotTheSkillItKnows()
        {
            var world = await TestWorld.CreateAsync();
            var owner = (await world.CreateSessionAsync()).Character;
            var pet = TestMates.Pet(owner.CharacterId, vnum: 709);
            pet.NpcMonster.BasicSkill = 200;
            pet.NpcMonster.BasicCooldown = 14;
            pet.NpcMonster.BasicRange = 1;
            await pet.SpawnAsync(owner, owner.MapInstance, 5, 5, world.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            var resolver = new SkillResolver(
                new NosCore.GameObject.Services.SkillService.SkillCatalog([new SkillDto { SkillVNum = 790, CastId = 0, Cooldown = 80, Range = 3, Effect = 791 }]),
                new NpcCombatCatalog([new NpcMonsterSkillDto { NpcMonsterVNum = 709, SkillVNum = 790 }], new(), [Causes(790, 1, 100)], [], []),
                _cards.Object, new PartnerSkillMultiplierService());

            var basic = resolver.ResolveBasic(pet.Entity.NotNull());

            Assert.IsNotNull(basic);
            Assert.AreEqual((short)0, basic.SkillVnum);
            Assert.AreEqual((short)200, basic.Effect);
            Assert.AreEqual((short)11, basic.AttackAnimation);
            Assert.AreEqual((short)14, basic.Cooldown);
            Assert.AreEqual((byte)1, basic.Range);
            Assert.AreEqual(0, basic.BCards.Count);
        }

        [TestMethod]
        public void UnknownCasterReturnsNull()
        {
            var resolver = new SkillResolver(new NosCore.GameObject.Services.SkillService.SkillCatalog(_skills.Values.ToList()), _catalog, _cards.Object, new PartnerSkillMultiplierService());
            Assert.IsNull(resolver.Resolve(new Mock<IAliveEntity>().Object, 1));
        }

        [TestMethod]
        public async Task CharacterResolvesByCastId()
        {
            var character = await NewCharacterAsync();
            var skills = character.Skills;
            skills.Clear();
            skills.TryAdd(100, new CharacterSkill { SkillVNum = 100, Skill = _skills[100] });
            skills.TryAdd(200, new CharacterSkill { SkillVNum = 200, Skill = _skills[200] });

            var resolver = new SkillResolver(new NosCore.GameObject.Services.SkillService.SkillCatalog(_skills.Values.ToList()), _catalog, _cards.Object, new PartnerSkillMultiplierService());
            var resolved = resolver.Resolve(character, 2);

            Assert.IsNotNull(resolved);
            Assert.AreEqual((short)200, resolved.SkillVnum);
            Assert.AreEqual(TargetHitType.AoeTargetHit, resolved.HitType);
        }

        // Ice Bolt (class) and Volcano's Magma Plating (specialist, class >= 32) share cast id 3.
        private static readonly SkillDto IceBolt = new() { SkillVNum = 263, CastId = 3, Class = 3, SkillType = 1 };
        private static readonly SkillDto MagmaPlating = new() { SkillVNum = 1081, CastId = 3, Class = 50, SkillType = 1 };

        private static async Task<PlayerComponentBundle> MageKnowingIceBoltAndMagmaPlatingAsync(bool transformed)
        {
            var character = await NewCharacterAsync();
            var skills = character.Skills;
            skills.Clear();
            skills.TryAdd(263, new CharacterSkill { SkillVNum = 263, Skill = IceBolt });
            skills.TryAdd(1081, new CharacterSkill { SkillVNum = 1081, Skill = MagmaPlating });
            if (transformed)
            {
                character.Transform();
            }
            return character;
        }

        [TestMethod]
        public async Task ATransformedCharacterCastsTheSpecialistSkillOfACastIdItsClassAlsoUses()
        {
            var character = await MageKnowingIceBoltAndMagmaPlatingAsync(transformed: true);

            Assert.AreEqual((short)1081, SkillResolver.FindLearned(character, 3)?.SkillVNum);
        }

        [TestMethod]
        public async Task AnUntransformedCharacterCastsTheClassSkillOfACastIdASpecialistAlsoUses()
        {
            var character = await MageKnowingIceBoltAndMagmaPlatingAsync(transformed: false);

            Assert.AreEqual((short)263, SkillResolver.FindLearned(character, 3)?.SkillVNum);
        }

        [TestMethod]
        public async Task CaptureResolvesThoughItsDataNamesAnUpgradeField()
        {
            // Every class's Capture skill carries a non-zero UpgradeSkill without being an upgrade.
            var capture = new SkillDto { SkillVNum = 209, CastId = 16, UpgradeSkill = 3, SkillType = 1 };
            var character = await NewCharacterAsync();
            var skills = character.Skills;
            skills.Clear();
            skills.TryAdd(100, new CharacterSkill { SkillVNum = 100, Skill = _skills[100] });
            skills.TryAdd(209, new CharacterSkill { SkillVNum = 209, Skill = capture });

            var resolved = new SkillResolver(new NosCore.GameObject.Services.SkillService.SkillCatalog(_skills.Values.ToList()), _catalog, _cards.Object, new PartnerSkillMultiplierService()).Resolve(character, 16);

            Assert.AreEqual((short)209, resolved?.SkillVnum);
        }

        [TestMethod]
        public async Task AnUpgradeAloneDoesNotStandInForItsBaseSkill()
        {
            var upgrade = new SkillDto { SkillVNum = 101, CastId = 1, UpgradeSkill = 100, SkillType = 2, Effect = 5 };
            var character = await NewCharacterAsync();
            var skills = character.Skills;
            skills.Clear();
            skills.TryAdd(101, new CharacterSkill { SkillVNum = 101, Skill = upgrade });

            Assert.IsNull(new SkillResolver(new NosCore.GameObject.Services.SkillService.SkillCatalog(_skills.Values.ToList()), _catalog, _cards.Object, new PartnerSkillMultiplierService()).Resolve(character, 1));
        }

        [TestMethod]
        public async Task AnOwnedUpgradeGivesTheSkillItsEffect()
        {
            var baseSkill = new SkillDto { SkillVNum = 100, CastId = 1, SkillType = 1, Effect = 515 };
            var upgrade = new SkillDto { SkillVNum = 101, CastId = 1, UpgradeSkill = 100, SkillType = 2, Effect = 539 };
            var character = await NewCharacterAsync();
            var skills = character.Skills;
            skills.Clear();
            skills.TryAdd(100, new CharacterSkill { SkillVNum = 100, Skill = baseSkill });
            skills.TryAdd(101, new CharacterSkill { SkillVNum = 101, Skill = upgrade });

            Assert.AreEqual((short)539, new SkillResolver(new NosCore.GameObject.Services.SkillService.SkillCatalog(_skills.Values.ToList()), _catalog, _cards.Object, new PartnerSkillMultiplierService()).Resolve(character, 1)?.Effect);
        }

        [TestMethod]
        public async Task LearnedUpgradesLengthenAndWidenTheSkillAndGiveItTheirElement()
        {
            var character = await NewCharacterAsync();
            var skills = character.Skills;
            skills.Clear();
            skills.TryAdd(BaseSkill, new CharacterSkill
            {
                SkillVNum = BaseSkill, Skill = new SkillDto { SkillVNum = BaseSkill, CastId = 1, SkillType = 1, Range = 4, TargetRange = 1 }
            });
            skills.TryAdd(FirstUpgrade, new CharacterSkill
            {
                SkillVNum = FirstUpgrade, Skill = new SkillDto { SkillVNum = FirstUpgrade, CastId = 1, UpgradeSkill = BaseSkill, SkillType = 2, Range = 4, Element = 2 }
            });
            skills.TryAdd(SecondUpgrade, new CharacterSkill
            {
                SkillVNum = SecondUpgrade, Skill = new SkillDto { SkillVNum = SecondUpgrade, CastId = 1, UpgradeSkill = BaseSkill, SkillType = 2, TargetRange = 3 }
            });

            var resolved = new SkillResolver(new NosCore.GameObject.Services.SkillService.SkillCatalog(_skills.Values.ToList()), _catalog, _cards.Object, new PartnerSkillMultiplierService()).Resolve(character, 1);

            Assert.IsNotNull(resolved);
            Assert.AreEqual((8, 4, 2), ((int)resolved.Range, (int)resolved.TargetRange, (int)resolved.Element));
        }

        private const short BaseSkill = 100;
        private const short FirstUpgrade = 101;
        private const short SecondUpgrade = 102;

        // Cards 10 to 19 share a card group, as do 20 to 29.
        private static BCardDto Causes(short skill, short card, int percent = 100) => new()
        {
            SkillVNum = skill, Type = BCardType.CardType.Buff, SubType = 11, FirstData = percent, SecondData = card
        };

        private static BCardDto MeleeAttack(short skill, int value) => new()
        {
            SkillVNum = skill, Type = BCardType.CardType.AttackPower, SubType = 21, FirstData = value
        };

        private async Task<List<BCardDto>> CastWithUpgradesAsync(List<BCardDto> bCards, params short[] upgrades)
        {
            var character = await NewCharacterAsync();
            var skills = character.Skills;
            skills.Clear();
            skills.TryAdd(BaseSkill, new CharacterSkill { SkillVNum = BaseSkill, Skill = _skills[BaseSkill] });
            foreach (var upgrade in upgrades)
            {
                skills.TryAdd(upgrade, new CharacterSkill
                {
                    SkillVNum = upgrade, Skill = new SkillDto { SkillVNum = upgrade, CastId = 1, UpgradeSkill = BaseSkill, SkillType = 2, Effect = -1 }
                });
            }

            var resolved = new SkillResolver(new NosCore.GameObject.Services.SkillService.SkillCatalog(_skills.Values.ToList()), new NpcCombatCatalog(new(), new(), bCards, new(), new()), _cards.Object, new PartnerSkillMultiplierService()).Resolve(character, 1);
            return resolved?.BCards.ToList() ?? throw new InvalidOperationException();
        }

        [TestMethod]
        public async Task ALearnedUpgradeAddsItsEffectsToTheSkill()
        {
            var bCards = await CastWithUpgradesAsync([MeleeAttack(BaseSkill, 150), MeleeAttack(FirstUpgrade, 100), MeleeAttack(SecondUpgrade, 150)],
                FirstUpgrade, SecondUpgrade);

            CollectionAssert.AreEqual(new[] { 150, 100, 150 }, bCards.Select(b => b.FirstData).ToArray());
        }

        [TestMethod]
        [DataRow((byte)0, 1510)]
        [DataRow((byte)4, 1514)]
        [DataRow((byte)9, 1519)]
        public async Task ATattooCausesTheCardOfItsLevel(byte level, int card)
        {
            const short tattooVNum = 687;
            var tattoo = new SkillDto { SkillVNum = tattooVNum, CastId = 40, Class = 27, SkillType = 1 };
            var character = await NewCharacterAsync();
            character.Skills.Clear();
            character.Skills.TryAdd(tattooVNum, new CharacterSkill { SkillVNum = tattooVNum, Skill = tattoo, Level = level });

            var resolved = new SkillResolver(new NosCore.GameObject.Services.SkillService.SkillCatalog([tattoo]),
                new NpcCombatCatalog(new(), new(), [Causes(tattooVNum, 1510)], new(), new()), _cards.Object, new PartnerSkillMultiplierService()).Resolve(character, 40);

            Assert.AreEqual(card, resolved?.BCards.Single().SecondData);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task ATattooIsCastAndListedTransformedOrNot(bool transformed)
        {
            var character = await MageKnowingIceBoltAndMagmaPlatingAsync(transformed);
            var tattoo = new SkillDto { SkillVNum = 694, CastId = 41, Class = 27, SkillType = 1 };
            character.Skills.TryAdd(694, new CharacterSkill { SkillVNum = 694, Skill = tattoo, Level = 4 });

            Assert.AreEqual((short)694, SkillResolver.FindLearned(character, 41)?.SkillVNum);
            var listed = character.GenerateSki(transformed);
            Assert.AreEqual((byte?)4, listed.Skills?.Single(s => s?.SkillVnum == 694)?.Level);
            Assert.AreEqual(transformed ? 1081 : 0, (int)listed.PrimarySkillVnum);
        }

        [TestMethod]
        public async Task AnUpgradeNotLearnedAddsNothing()
        {
            var bCards = await CastWithUpgradesAsync([MeleeAttack(BaseSkill, 150), MeleeAttack(FirstUpgrade, 100)]);

            CollectionAssert.AreEqual(new[] { 150 }, bCards.Select(b => b.FirstData).ToArray());
        }

        [TestMethod]
        public async Task AnUpgradesCardTakesThePlaceOfTheSkillsCardOfTheSameGroup()
        {
            var bCards = await CastWithUpgradesAsync([Causes(BaseSkill, 17), Causes(FirstUpgrade, 18)], FirstUpgrade);

            CollectionAssert.AreEqual(new[] { 18 }, bCards.Select(b => b.SecondData).ToArray());
        }

        [TestMethod]
        public async Task AnUpgradeCausingTheSameCardReplacesItsChance()
        {
            var bCards = await CastWithUpgradesAsync([Causes(BaseSkill, 7, 60), Causes(FirstUpgrade, 7, 90)], FirstUpgrade);

            CollectionAssert.AreEqual(new[] { 90 }, bCards.Select(b => b.FirstData).ToArray());
        }

        [TestMethod]
        public async Task TheLastLearnedUpgradeOfACardGroupWins()
        {
            var bCards = await CastWithUpgradesAsync([Causes(BaseSkill, 39), Causes(FirstUpgrade, 30), Causes(SecondUpgrade, 31)],
                FirstUpgrade, SecondUpgrade);

            CollectionAssert.AreEqual(new[] { 31 }, bCards.Select(b => b.SecondData).ToArray());
        }

        [TestMethod]
        public async Task AnUpgradesCardOfAnotherGroupIsAdded()
        {
            var bCards = await CastWithUpgradesAsync([Causes(BaseSkill, 17), Causes(FirstUpgrade, 25)], FirstUpgrade);

            CollectionAssert.AreEqual(new[] { 17, 25 }, bCards.Select(b => b.SecondData).ToArray());
        }

        [TestMethod]
        public async Task CardsWithoutAGroupAreNotReplacedByOneAnother()
        {
            _cards.Setup(c => c.GetCard(It.IsAny<short>())).Returns<short>(id => new CardDto { CardId = id, GroupId = 0 });

            var bCards = await CastWithUpgradesAsync([Causes(BaseSkill, 1), Causes(FirstUpgrade, 2)], FirstUpgrade);

            CollectionAssert.AreEqual(new[] { 1, 2 }, bCards.Select(b => b.SecondData).ToArray());
        }

        [TestMethod]
        public async Task CharacterWithoutMatchingCastIdReturnsNull()
        {
            var character = await NewCharacterAsync();
            var skills = character.Skills;
            skills.Clear();
            skills.TryAdd(100, new CharacterSkill { SkillVNum = 100, Skill = _skills[100] });

            var resolver = new SkillResolver(new NosCore.GameObject.Services.SkillService.SkillCatalog(_skills.Values.ToList()), _catalog, _cards.Object, new PartnerSkillMultiplierService());
            Assert.IsNull(resolver.Resolve(character, 999));
        }
    }
}
