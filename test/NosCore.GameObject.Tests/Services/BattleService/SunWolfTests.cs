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
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.MovementService;
using NosCore.GameObject.Services.PathfindingService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Map;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // The Sunchaser's Wolf Charge (1393) has the wolf (3134) cast its own 1651, a dash; Back Kick (1398) its
    // 1652, a blow at 2 cells. Nature's Healing (1396) brings the wolf back and puts card 905 on both.
    [TestClass]
    public class SunWolfTests
    {
        private const short SunWolf = 3134;
        private const short WolfCharge = 1393;
        private const short WolfChargeBlow = 1651;
        private const short BackKick = 1398;
        private const short BackKickBlow = 1652;
        private const short NaturesHealing = 1396;
        private const short NaturesHealingCard = 905;
        private const short CallOfTheWildCard = 909;
        private const short DeathsTouchCard = 902;
        private const short BlindingLightCard = 903;
        private const short ExposeWeaknessesCard = 904;
        private const short PowerOfTheSunCard = 911;

        private TestWorld World;
        private ClientSession _session;
        private MapInstance _map;
        private MonsterComponentBundle _enemy;
        private Mock<IBattleService> _battle;
        private Mock<IRandomProvider> _random;
        private SunWolfService _service;
        private MonsterAi _ai;
        private long _fallenWolfId;

        private PlayerComponentBundle Player => _session.Character;

        private NpcComponentBundle Wolf => Player.LivingSunWolf().NotNull();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _map = Player.MapInstance;
            _map.Map = new GameObject.Map.Map { MapId = 0, NameI18NKey = "openField", Data = [60, 0, 60, 0, .. new byte[60 * 60]] };
            var player = Player;
            (player.PositionX, player.PositionY, player.Level) = (10, 10, 90);
            _enemy = _map.SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 2, MaxHp = 100000 }, 18, 10, false);

            World.Inject(new List<NpcMonsterDto>
            {
                new()
                {
                    NpcMonsterVNum = SunWolf, Race = 2, Level = 1, MaxHp = 521, MaxMp = 60, HpBonus = 400, IsHostile = true, NoticeRange = 12,
                    CanWalk = true, BasicRange = 2, BasicCooldown = 12, Speed = 14, PetInfoVal1 = 15, PetInfoVal2 = 6, PetInfoVal3 = 2,
                },
            });
            World.Inject<INpcMonsterCatalog>(World.Create<NpcMonsterCatalog>());
            World.Inject(new List<NpcMonsterSkillDto> { new() { NpcMonsterVNum = SunWolf, SkillVNum = WolfChargeBlow } });
            World.Inject(new List<BCardDto>
            {
                new() { SkillVNum = WolfCharge, Type = BCardType.CardType.LordHatus, SubType = 21, FirstData = 100, SecondData = WolfChargeBlow },
                new() { SkillVNum = BackKick, Type = BCardType.CardType.LordHatus, SubType = 21, FirstData = 100, SecondData = BackKickBlow },
            });
            World.Inject<INpcCombatCatalog>(World.Create<NpcCombatCatalog>());
            World.Inject<ISkillCatalog>(new SkillCatalog(
            [
                new() { SkillVNum = WolfChargeBlow, Range = 9, Type = SkillInfo.DashType },
                new() { SkillVNum = BackKickBlow, Range = 2 },
            ]));
            var cards = World.Freeze<Mock<ICardCatalog>>();
            foreach (var card in new[] { NaturesHealingCard, CallOfTheWildCard, DeathsTouchCard, BlindingLightCard, ExposeWeaknessesCard, PowerOfTheSunCard })
            {
                cards.Setup(c => c.GetCard(card)).Returns(new CardDto { CardId = card, GroupId = card, Duration = 80 });
                cards.Setup(c => c.GetCardBCards(card)).Returns([]);
            }

            _random = World.Freeze<Mock<IRandomProvider>>();
            _battle = World.Freeze<Mock<IBattleService>>();
            _battle.Setup(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>())).ReturnsAsync(true);
            World.Inject<IMateStatsService>(World.Create<MateStatsService>());
            World.Inject<IBuffService>(World.Create<BuffService>());
            World.Inject<IMateAttackService>(World.Create<MateAttackService>());
            World.Inject<IAggroService>(World.Create<AggroService>());
            World.Inject<IPathfindingService>(World.Create<GameObject.Services.PathfindingService.PathfindingService>());
            _service = World.Create<SunWolfService>();
            _ai = World.Create<MonsterAi>();
            Player.Skills[WolfCharge] = new CharacterSkill { SkillVNum = WolfCharge, Skill = new SkillDto { SkillVNum = WolfCharge } };
        }

        [TestMethod]
        public async Task TheWolfAppearsBesideTheSpecialistAtTheirLevel() =>
            await new Spec("A specialist whose skills command the Sun Wolf calls it as they transform")
                .WhenAsync(TheSpecialistTransforms)
                .Then(TheWolfShouldStandBesideItsOwner)
                .And(TheWolfShouldHaveThePetsVitalsOfLevelNinety)
                .And(TheWolfShouldHaveAppearedAsASummonOfItsOwner)
                .ExecuteAsync();

        [TestMethod]
        public async Task OtherSpecialistsCallNoWolf() =>
            await new Spec("A specialist with no such skill calls no wolf")
                .Given(ThePlayerHasNoWolfSkill)
                .WhenAsync(TheSpecialistTransforms)
                .Then(NoWolfShouldBeOnTheMap)
                .ExecuteAsync();

        [TestMethod]
        public async Task TheWolfLeavesWithTheSpecialist() =>
            await new Spec("The wolf leaves once its owner takes the specialist card off")
                .GivenAsync(TheSpecialistTransforms)
                .WhenAsync(TheSpecialistTurnsBack)
                .Then(NoWolfShouldBeOnTheMap)
                .ExecuteAsync();

        [TestMethod]
        public async Task TheWolfWaitsWhileItsOwnerRides() =>
            await new Spec("The wolf is away while its owner rides and back once they get off")
                .GivenAsync(TheSpecialistTransforms)
                .And(TheOwnerMounts)
                .AndAsync(TheMapTicks)
                .Then(NoWolfShouldBeOnTheMap)
                .When(TheOwnerDismounts)
                .AndAsync(TheMapTicks)
                .Then(TheWolfShouldStandBesideItsOwner)
                .ExecuteAsync();

        [TestMethod]
        public async Task TheWolfGrowsWithItsOwner() =>
            await new Spec("When its owner gains a level the wolf gains it too, with the vitals of that level")
                .GivenAsync(TheSpecialistTransforms)
                .And(TheOwnerReachesLevel_, (byte)91)
                .WhenAsync(TheMapTicks)
                .Then(TheWolfShouldHaveGrownToLevel_, (byte)91)
                .ExecuteAsync();

        [TestMethod]
        public async Task AWolfItsOwnerLeftBehindGoes() =>
            await new Spec("A wolf whose owner is no longer on the map goes")
                .GivenAsync(TheSpecialistTransforms)
                .And(TheOwnerLeavesTheMap)
                .WhenAsync(TheMapTicks)
                .Then(NoWolfShouldBeOnTheMap)
                .ExecuteAsync();

        [TestMethod]
        public async Task AFallenWolfStaysDown() =>
            await new Spec("A wolf that falls does not come back by itself")
                .GivenAsync(TheSpecialistTransforms)
                .And(TheWolfFalls)
                .WhenAsync(TheMapTicksAfter_Seconds, 0)
                .AndAsync(TheMapTicksAfter_Seconds, 60)
                .Then(NoWolfShouldBeOnTheMap)
                .ExecuteAsync();

        [TestMethod]
        public async Task AFallenWolfDoesNotStayLyingOnTheMap() =>
            await new Spec("The client keeps a fallen wolf on the ground until it is told that it left")
                .GivenAsync(TheSpecialistTransforms)
                .And(TheWolfFalls)
                .WhenAsync(TheMapTicks)
                .Then(TheFallenWolfShouldHaveLeft)
                .ExecuteAsync();

        [TestMethod]
        public async Task AWolfRaisedAtOnceLeavesNoBodyBehind() =>
            await new Spec("Nature's Healing cast before the map noticed the fall takes the fallen wolf away as well")
                .GivenAsync(TheSpecialistTransforms)
                .And(TheWolfFalls)
                .WhenAsync(NaturesHealingIsCast)
                .Then(TheFallenWolfShouldHaveLeft)
                .And(TheWolfShouldStandBesideItsOwner)
                .ExecuteAsync();

        [TestMethod]
        public async Task CallOfTheWildBringsAFallenWolfBack() =>
            await new Spec("While its owner holds Call of the Wild, a fallen wolf is back within a second")
                .GivenAsync(TheSpecialistTransforms)
                .AndAsync(TheOwnerHoldsCallOfTheWild)
                .And(TheWolfFalls)
                .WhenAsync(TheMapTicksAfter_Seconds, 0)
                .Then(NoWolfShouldBeOnTheMap)
                .WhenAsync(TheMapTicksAfter_Seconds, 1)
                .Then(TheWolfShouldStandBesideItsOwner)
                .ExecuteAsync();

        [TestMethod]
        public async Task AFallenWolfGetsUpWithItsOwner() =>
            await new Spec("A fallen wolf is back once its owner has died and revived")
                .GivenAsync(TheSpecialistTransforms)
                .And(TheWolfFalls)
                .AndAsync(TheMapTicks)
                .And(TheOwnerDies)
                .AndAsync(TheMapTicks)
                .And(TheOwnerRevives)
                .WhenAsync(TheMapTicks)
                .Then(TheWolfShouldStandBesideItsOwner)
                .ExecuteAsync();

        [TestMethod]
        public async Task NaturesHealingRaisesTheWolfAndHealsBoth() =>
            await new Spec("Nature's Healing brings a fallen wolf back at once and puts its card on the wolf and its owner")
                .GivenAsync(TheSpecialistTransforms)
                .And(TheWolfFalls)
                .AndAsync(TheMapTicks)
                .WhenAsync(NaturesHealingIsCast)
                .Then(TheWolfShouldStandBesideItsOwner)
                .And(BothShouldHoldNaturesHealing)
                .ExecuteAsync();

        [TestMethod]
        public async Task TheOwnersClientWalksTheWolf() =>
            await new Spec("The owner's client walks the wolf, and everyone on the map sees each step")
                .GivenAsync(TheSpecialistTransforms)
                .WhenAsync(_WalksTheWolfTo__, _session, (short)13, (short)12)
                .Then(TheWolfShouldStandAt__, (short)13, (short)12)
                .And(TheWolfsStepShouldHaveBeenShown)
                .ExecuteAsync();

        [TestMethod]
        public async Task NobodyElseWalksTheWolf() =>
            await new Spec("Another player's client cannot walk the wolf")
                .GivenAsync(TheSpecialistTransforms)
                .WhenAsync(AnotherPlayerWalksTheWolf)
                .Then(TheWolfShouldStandBesideItsOwner)
                .ExecuteAsync();

        [TestMethod]
        public async Task TheServerLeavesTheWalkToTheOwnersClient() =>
            await new Spec("A wolf within sixteen cells of its owner only moves when the owner's client walks it")
                .GivenAsync(TheSpecialistTransforms)
                .AndAsync(_WalksTheWolfTo__, _session, (short)12, (short)10)
                .And(TheOwnerStandsAt__, (short)18, (short)18)
                .WhenAsync(TheWolfActs)
                .Then(TheWolfShouldStandAt__, (short)12, (short)10)
                .ExecuteAsync();

        [TestMethod]
        public async Task AWolfLeftFarBehindTeleports() =>
            await new Spec("A wolf more than sixteen cells away appears beside its owner")
                .GivenAsync(TheSpecialistTransforms)
                .And(TheOwnerStandsAt__, (short)40, (short)10)
                .WhenAsync(TheWolfActs)
                .Then(TheWolfShouldStandBesideItsOwner)
                .And(TheWolfShouldHaveTeleported)
                .ExecuteAsync();

        [TestMethod]
        public async Task TheWolfRestsWithItsOwner() =>
            await new Spec("The wolf sits down when its owner does")
                .GivenAsync(TheSpecialistTransforms)
                .And(TheOwnerSitsDown)
                .WhenAsync(TheWolfActs)
                .Then(TheWolfShouldBeSitting)
                .ExecuteAsync();

        [TestMethod]
        public async Task TheWolfPicksNoFight() =>
            await new Spec("A hostile monster in the wolf's sight is left alone until the owner's client sends the wolf at it")
                .GivenAsync(TheSpecialistTransforms)
                .And(TheEnemyStandsAt__, (short)12, (short)10)
                .WhenAsync(TheWolfActs)
                .Then(TheWolfShouldNotHaveStruck)
                .ExecuteAsync();

        [TestMethod]
        public async Task TheWolfStrikesWhatItsOwnersClientSendsItAt() =>
            await new Spec("The wolf gives a plain blow to the monster the owner's client sends it at, once every 1.2 seconds")
                .GivenAsync(TheSpecialistTransforms)
                .And(TheEnemyStandsAt__, (short)12, (short)10)
                .WhenAsync(TheOwnerSendsTheWolfAtTheEnemyAfter_Milliseconds, 0)
                .Then(TheWolfShouldHaveStruckTheEnemyWith_, (short?)null)
                .WhenAsync(TheOwnerSendsTheWolfAtTheEnemyAfter_Milliseconds, 1100)
                .Then(TheWolfShouldHaveStruck_Times, 1)
                .WhenAsync(TheOwnerSendsTheWolfAtTheEnemyAfter_Milliseconds, 100)
                .Then(TheWolfShouldHaveStruck_Times, 2)
                .ExecuteAsync();

        [TestMethod]
        public async Task WolfChargeDashesTheWolfOntoTheTarget() =>
            await new Spec("Wolf Charge has the wolf dash next to the target and cast its own skill at once")
                .GivenAsync(TheSpecialistTransforms)
                .WhenAsync(TheOwnerCasts_AtTheEnemy, WolfCharge)
                .AndAsync(TheWolfActs)
                .Then(TheWolfShouldStandBesideTheEnemy)
                .And(TheWolfShouldNotHaveTeleported)
                .And(TheOrderShouldHaveBeenShown)
                .And(TheWolfShouldHaveStruckTheEnemyWith_, (short?)WolfChargeBlow)
                .ExecuteAsync();

        [TestMethod]
        public async Task BackKickHasTheWolfLeapFirst() =>
            await new Spec("Back Kick has a wolf three cells away or more teleport to the target before it strikes")
                .GivenAsync(TheSpecialistTransforms)
                .WhenAsync(TheOwnerCasts_AtTheEnemy, BackKick)
                .AndAsync(TheWolfActs)
                .Then(TheWolfShouldStandBesideTheEnemy)
                .And(TheWolfShouldHaveTeleported)
                .And(TheWolfShouldHaveStruckTheEnemyWith_, (short?)BackKickBlow)
                .ExecuteAsync();

        [TestMethod]
        public async Task AnOrderIsCarriedOutOnce() =>
            await new Spec("The wolf casts the ordered skill once and then waits for its owner's client")
                .GivenAsync(TheSpecialistTransforms)
                .AndAsync(TheOwnerCasts_AtTheEnemy, WolfCharge)
                .AndAsync(TheWolfActs)
                .WhenAsync(TheWolfActsAfter_Milliseconds, 5000)
                .Then(TheWolfShouldHaveStruck_Times, 1)
                .ExecuteAsync();

        [TestMethod]
        public async Task DeathsTouchLastsLongerUnderTheWolf() =>
            await new Spec("Each blow of the wolf may add three seconds to Death's Touch, twice at most")
                .GivenAsync(TheSpecialistTransforms)
                .AndAsync(TheEnemyHolds_With_, DeathsTouchCard, BCardEffect.DrainSunWolfDurationIncreasedChance, 50, 2)
                .WhenAsync(TheWolfHitsTheEnemy_Times, 3)
                .Then(DeathsTouchShouldEndIn_Seconds, 14)
                .ExecuteAsync();

        [TestMethod]
        public async Task TheOwnersBlowsDoNotProlongDeathsTouch() =>
            await new Spec("A blow of the owner adds nothing to Death's Touch")
                .GivenAsync(TheSpecialistTransforms)
                .AndAsync(TheEnemyHolds_With_, DeathsTouchCard, BCardEffect.DrainSunWolfDurationIncreasedChance, 50, 2)
                .WhenAsync(TheOwnersBlowLandsOnTheEnemy)
                .Then(DeathsTouchShouldEndIn_Seconds, 8)
                .ExecuteAsync();

        [TestMethod]
        public async Task ABlindedTargetIsExposedByTheWolf() =>
            await new Spec("A target of Blinding Light that the wolf hits gets Expose Weaknesses")
                .GivenAsync(TheSpecialistTransforms)
                .AndAsync(TheEnemyHolds_With_, BlindingLightCard, BCardEffect.DrainSunWolfCastsEffectChance, 50, (int)ExposeWeaknessesCard)
                .WhenAsync(TheWolfHitsTheEnemy_Times, 1)
                .Then(TheEnemyShouldBeExposed)
                .ExecuteAsync();

        [TestMethod]
        [DataRow(11, true)]
        [DataRow(10, false)]
        public async Task PowerOfTheSunNeedsAHealthyWolf(int wolfHpPercent, bool stronger)
        {
            await TheSpecialistTransforms();
            var stats = BattleStats.Provider(World.Create<IBuffService>(), World.Create<EquipmentStatsService>());
            await Hold(Player, PowerOfTheSunCard, BCardEffect.BossMonstersSkillSunchaserAttackWhenSunWolfHealthy, 10, 10);
            var wolf = Wolf;
            wolf.MaxHp = 1000;
            wolf.Hp = wolfHpPercent * 10;

            Assert.AreEqual(stronger ? 10 : 0, stats.GetStats(Player).AttackPercent.Melee);
        }

        private Task TheSpecialistTransforms() => _service.CallAsync(Player);

        private Task TheSpecialistTurnsBack() => _service.DismissAsync(Player);

        private void ThePlayerHasNoWolfSkill() => Player.Skills.Clear();

        private void TheOwnerMounts() => _session.Character.Mount();

        private void TheOwnerDismounts() => _session.Character.Dismount();

        private void TheOwnerLeavesTheMap() => _map.EcsWorld.DestroyEntity(Player.Entity);

        private void TheWolfFalls()
        {
            var wolf = Wolf;
            _fallenWolfId = wolf.VisualId;
            wolf.Hp = 0;
            wolf.IsAlive = false;
        }

        private void TheOwnerDies() => Player.Fall();

        private void TheOwnerRevives() => Player.StandUp(100, 100);

        private void TheOwnerSitsDown()
        {
            var player = Player;
            player.IsSitting = true;
        }

        private void TheOwnerStandsAt__(short x, short y)
        {
            var player = Player;
            (player.PositionX, player.PositionY) = (x, y);
        }

        private void TheEnemyStandsAt__(short x, short y) => (_enemy.PositionX, _enemy.PositionY) = (x, y);

        private Task TheMapTicks() => _service.TickAsync(_map);

        private Task TheMapTicksAfter_Seconds(int seconds)
        {
            World.Clock.Advance(Duration.FromSeconds(seconds));
            return TheMapTicks();
        }

        private Task TheWolfActs() => _ai.TickAsync(Wolf);

        private Task TheWolfActsAfter_Milliseconds(int milliseconds)
        {
            World.Clock.Advance(Duration.FromMilliseconds(milliseconds));
            return TheWolfActs();
        }

        private Task Hold(IAliveEntity bearer, short cardId, BCardEffect effect, int first, int second) =>
            World.Create<IBuffService>().ApplyAsync(bearer, new CardDto { CardId = cardId, GroupId = cardId, Duration = 80 },
                [Line(effect, first, second)], Player);

        private static BCardDto Line(BCardEffect effect, int first, int second) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second };

        private Task TheOwnerHoldsCallOfTheWild() =>
            Hold(Player, CallOfTheWildCard, BCardEffect.BossMonstersSkillSunWolfResurrected, 100, 0);

        private Task TheEnemyHolds_With_(short cardId, BCardEffect effect, int first, int second) => Hold(_enemy, cardId, effect, first, second);

        private Task TheOwnerCasts_AtTheEnemy(short skillVNum) => _service.FollowCastAsync(Player,
            World.Create<SkillResolver>().Describe(new SkillDto { SkillVNum = skillVNum }, SpPartnerRank.NotIdentifiedYet), _enemy);

        private Task NaturesHealingIsCast()
        {
            var skill = World.Create<SkillResolver>().Describe(new SkillDto { SkillVNum = NaturesHealing }, SpPartnerRank.NotIdentifiedYet) with
            {
                BCards =
                [
                    Line(BCardEffect.BossMonstersSkillSunWolfAndCasterBuffChance, 100, NaturesHealingCard),
                    Line(BCardEffect.BossMonstersSkillSunWolfResurrected, 100, NaturesHealingCard),
                ],
            };
            return _service.FollowCastAsync(Player, skill, null);
        }

        private Task<bool> _WalksTheWolfTo__(ClientSession session, short x, short y)
        {
            World.Clock.Advance(Duration.FromSeconds(1));
            return World.UseReal<IWalkService, WalkService>().Create<MateControlService>().MoveAsync(session.Character, Wolf.VisualId, x, y);
        }

        private async Task AnotherPlayerWalksTheWolf()
        {
            var other = await World.CreateSessionAsync();
            other.Character.MapInstance = _map;
            Assert.IsFalse(await _WalksTheWolfTo__(other, 13, 12));
        }

        private Task TheOwnerSendsTheWolfAtTheEnemyAfter_Milliseconds(int milliseconds)
        {
            World.Clock.Advance(Duration.FromMilliseconds(milliseconds));
            return World.Create<MateControlService>().AttackAsync(Player, Wolf.VisualId, _enemy);
        }

        private async Task TheWolfHitsTheEnemy_Times(int times)
        {
            var onHit = World.Create<OnHitBuffService>();
            for (var i = 0; i < times; i++)
            {
                await onHit.TriggerAsync(Wolf, _enemy, false, [], false);
            }
        }

        private Task TheOwnersBlowLandsOnTheEnemy() => World.Create<OnHitBuffService>().TriggerAsync(Player, _enemy, false, [], false);

        private void NoWolfShouldBeOnTheMap() => Assert.IsFalse(_map.EnumerateNpcs().Any(n => n.VNum == SunWolf));

        private void TheFallenWolfShouldHaveLeft() =>
            Assert.AreEqual(1, Sent<OutPacket>().Count(p => p.VisualType == VisualType.Npc && p.VisualId == _fallenWolfId));

        private void TheWolfShouldStandBesideItsOwner() => ShouldStandBeside(Player);

        private void TheWolfShouldStandBesideTheEnemy() => ShouldStandBeside(_enemy);

        private void ShouldStandBeside(IAliveEntity entity)
        {
            var wolf = Wolf;
            Assert.IsTrue(System.Math.Abs(wolf.PositionX - entity.PositionX) <= 1 && System.Math.Abs(wolf.PositionY - entity.PositionY) <= 1,
                $"({wolf.PositionX},{wolf.PositionY}) against ({entity.PositionX},{entity.PositionY})");
        }

        private void TheOwnerReachesLevel_(byte level)
        {
            var player = Player;
            player.Level = level;
        }

        private void TheWolfShouldHaveGrownToLevel_(byte level)
        {
            Assert.AreEqual(level, Wolf.Level);
            Assert.IsTrue(Wolf.MaxHp > 40571 && Wolf.MaxMp > 2775);
        }

        private void TheWolfShouldHaveThePetsVitalsOfLevelNinety()
        {
            Assert.AreEqual((byte)90, Wolf.Level);
            Assert.AreEqual((40571, 2775), (Wolf.MaxHp, Wolf.MaxMp));
            Assert.AreEqual(Wolf.MaxHp, Wolf.Hp);
        }

        private void TheWolfShouldHaveAppearedAsASummonOfItsOwner()
        {
            var look = Sent<InPacket>().Single(p => p.VNum == "3134").InNonPlayerSubPacket.NotNull();
            Assert.AreEqual((Player.VisualId, SpawnEffectType.Summon), (look.Owner, look.SpawnEffect));
        }

        private void BothShouldHoldNaturesHealing()
        {
            var buffs = World.Create<IBuffService>();
            Assert.IsTrue(buffs.HasBuff(Player, NaturesHealingCard) && buffs.HasBuff(Wolf, NaturesHealingCard));
        }

        private void TheWolfShouldStandAt__(short x, short y) => Assert.AreEqual((x, y), (Wolf.PositionX, Wolf.PositionY));

        private void TheWolfsStepShouldHaveBeenShown() => PacketAssert.AreEqual(
            new MovePacket { VisualType = VisualType.Npc, VisualEntityId = Wolf.VisualId, MapX = 13, MapY = 12, Speed = 14 },
            Sent<MovePacket>().Single());

        private void TheWolfShouldHaveTeleported() => Assert.AreEqual(1, Sent<TpPacket>().Count(p => p.VisualType == VisualType.Npc));

        private void TheWolfShouldNotHaveTeleported() => Assert.AreEqual(0, Sent<TpPacket>().Count(p => p.VisualType == VisualType.Npc));

        private void TheWolfShouldBeSitting()
        {
            Assert.IsTrue(Wolf.IsSitting);
            Assert.IsTrue(Sent<RestPacket>().Single(p => p.VisualType == VisualType.Npc).IsSitting);
        }

        private void TheOrderShouldHaveBeenShown() => Assert.AreEqual((ushort)616, Sent<GroundEffectPacket>().Single().Effect);

        private void TheWolfShouldNotHaveStruck() => TheWolfShouldHaveStruck_Times(0);

        private void TheWolfShouldHaveStruck_Times(int times) =>
            _battle.Verify(b => b.Hit(It.Is<IAliveEntity>(o => o.IsSunWolf()), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()), Times.Exactly(times));

        private void TheWolfShouldHaveStruckTheEnemyWith_(short? skillVNum) =>
            _battle.Verify(b => b.Hit(It.Is<IAliveEntity>(o => o.IsSunWolf()),
                It.Is<IAliveEntity>(t => t.VisualType == VisualType.Monster && t.VisualId == _enemy.VisualId),
                It.Is<HitArguments>(a => skillVNum == null ? a.Skill == null : a.Skill != null && a.Skill.SkillVNum == skillVNum)), Times.Once);

        private void DeathsTouchShouldEndIn_Seconds(int seconds)
        {
            var buff = World.Create<IBuffService>().GetActiveBuffs(_enemy).Single(b => b.CardId == DeathsTouchCard);
            Assert.AreEqual(Duration.FromSeconds(seconds), buff.ExpiresAt - World.Clock.GetCurrentInstant());
        }

        private void TheEnemyShouldBeExposed() => Assert.IsTrue(World.Create<IBuffService>().HasBuff(_enemy, ExposeWeaknessesCard));

        private IEnumerable<T> Sent<T>() => _map.LastPackets.OfType<T>();
    }
}
