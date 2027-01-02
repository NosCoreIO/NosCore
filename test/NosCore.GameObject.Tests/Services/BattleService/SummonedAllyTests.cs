//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.TimeSpace;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Map;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // A partner carrying type 77 subtype 1 (10% chance of Mini-Infernos) and the Mini-Inferno itself,
    // which disappears after hitting or after a while and carries type 77 subtype 2 (3%) on death.
    [TestClass]
    public class SummonedAllyTests
    {
        private const short MiniInferno = 2104;
        private const byte PartnerLevel = 85;

        private static readonly NpcMonsterDto MiniInfernoData = new()
        {
            NpcMonsterVNum = MiniInferno, MaxHp = 25, Level = 1, IsHostile = true, NoticeRange = 12, CanWalk = true,
            BasicRange = 1, BasicCooldown = 10, DisappearAfterHitting = true, DisappearAfterSeconds = true,
        };

        private const short Trap = 2719;
        private const short AimedX = 6;
        private const short AimedY = 4;

        private static readonly NpcMonsterDto TrapData = new()
        {
            NpcMonsterVNum = Trap, MaxHp = 224, Level = 1, IsHostile = true, NoticeRange = 5,
            DisappearAfterHitting = true, DisappearAfterSeconds = true,
        };

        private const short Cloud = 1438;
        private const short Spider = 989;

        private static readonly NpcMonsterDto CloudData = new()
        {
            NpcMonsterVNum = Cloud, MaxHp = 50, Level = 1, DisappearAfterSeconds = true,
        };

        private static readonly NpcMonsterDto SpiderData = new()
        {
            NpcMonsterVNum = Spider, MaxHp = 20210, Level = 1, DisappearAfterHitting = true, DisappearAfterSeconds = true,
        };

        private const short FireMine = 946;

        private static readonly NpcMonsterDto FireMineData = new()
        {
            NpcMonsterVNum = FireMine, MaxHp = 1, Level = 1, NoticeRange = 10, CanWalk = true, DisappearAfterHitting = true,
        };

        private const short Miniature = 416;
        private const short Totem = 2349;

        private static readonly NpcMonsterDto MiniatureData = new()
        {
            NpcMonsterVNum = Miniature, MaxHp = 250, Level = 40, NoticeRange = 10, CanWalk = true, LosesHpOverTime = true,
        };

        private static readonly NpcMonsterDto TotemData = new()
        {
            NpcMonsterVNum = Totem, MaxHp = 20170, Level = 80, NoticeRange = 10, LosesHpOverTime = true,
        };

        private TestWorld World;
        private ClientSession _session;
        private ClientSession _opponent;
        private MapInstance _map;
        private Mate _partner;
        private MonsterComponentBundle _enemy;
        private Mock<IRandomProvider> _random;
        private Mock<IBattleService> _battle;
        private Mock<IGameEventDispatcher> _gameEvents;
        private MonsterComponentBundle _ally;
        private Mock<IScriptedInstanceService> _timeSpaces;
        private Mock<IExperienceProgressionService> _experience;

        private PlayerComponentBundle Player => _session.Character;

        private MateComponentBundle Partner => _partner.Entity.NotNull();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _map = Player.MapInstance;

            _partner = TestMates.Partner(Player.CharacterId, level: PartnerLevel);
            Player.Mates[_partner.MateTransportId] = _partner;
            await _partner.SpawnAsync(Player, _map, 5, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            _enemy = _map.SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 2, MaxHp = 1000, IsHostile = true }, 6, 5, false);

            World.Inject(new List<NpcMonsterDto> { MiniInfernoData, TrapData, FireMineData, MiniatureData, TotemData, CloudData, SpiderData });
            World.UseReal<INpcMonsterCatalog, NpcMonsterCatalog>();
            World.Inject(new List<BCardDto>
            {
                new()
                {
                    NpcMonsterVNum = _partner.NpcMonster.NpcMonsterVNum, Type = BCardType.CardType.SummonAndRecoverHp,
                    SubType = 11, FirstData = 10, SecondData = MiniInferno,
                },
                new()
                {
                    NpcMonsterVNum = MiniInferno, Type = BCardType.CardType.SummonAndRecoverHp, SubType = 21, FirstData = 3,
                    Slot = 2,
                },
            });
            World.UseReal<INpcCombatCatalog, NpcCombatCatalog>();
            _random = World.Freeze<Mock<IRandomProvider>>();
            _gameEvents = World.Freeze<Mock<IGameEventDispatcher>>();
            World.UseReal<ISummonService, SummonService>();
            _battle = new Mock<IBattleService>();
            _battle.Setup(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()))
                .ReturnsAsync(true);
        }

        [TestMethod]
        public async Task ALuckyAttackCallsAlliesBesideThePartner()
        {
            await new Spec("A partner's attack that rolls under its chance calls one to three Mini-Infernos beside it")
                .Given(TheChanceRollIs_, 9)
                .And(TheAllyCountRollIs_, 2)
                .WhenAsync(ThePartnerAttacks)
                .Then(_AlliesShouldStandBesideThePartner, 2)
                .And(TheAlliesShouldHaveThePartnersLevel)
                .And(TheAlliesShouldHaveAppearedToTheMap)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnluckyAttackCallsNobody()
        {
            await new Spec("A partner's attack that rolls its chance or above calls nobody")
                .Given(TheChanceRollIs_, 10)
                .And(TheAllyCountRollIs_, 3)
                .WhenAsync(ThePartnerAttacks)
                .Then(_AlliesShouldStandBesideThePartner, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAllyIsOnThePlayersSide()
        {
            await new Spec("An ally neither hurts nor can be hurt by its side, and fights the monsters")
                .GivenAsync(AnAllyWasCalled)
                .Then(ThePlayerShouldNotBeAbleToAttackTheAlly)
                .And(TheAllyShouldNotBeAbleToAttackThePlayer)
                .And(TheAllyAndTheMonsterShouldBeAbleToAttackEachOther)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAllyGoesForAMonsterNotThePlayer()
        {
            await new Spec("An ally picks the monster to attack, even with the player standing as close")
                .GivenAsync(AnAllyWasCalled)
                .And(ThePlayerStandsAt_, (short)5, (short)6)
                .WhenAsync(TheAllyTakesItsTurn)
                .Then(TheAllyShouldHaveSwungAtTheMonster)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonsterDoesNotGoForAnAlly()
        {
            await new Spec("A hostile monster with no player or partner in reach leaves an ally next to it alone")
                .GivenAsync(AnAllyWasCalled)
                .And(ThePlayerStandsAt_, (short)30, (short)30)
                .And(ThePartnerStandsAt_, (short)30, (short)31)
                .WhenAsync(TheMonsterTakesItsTurn)
                .Then(NobodyShouldHaveBeenSwungAt)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAllysBlowCountsAsItsSummoners()
        {
            await new Spec("The damage an ally deals is credited to its summoner")
                .GivenAsync(AnAllyWasCalled)
                .WhenAsync(TheAllyDeals_DamageToTheMonster, 40)
                .Then(TheMonstersHitListShouldCredit_ToThePartner, 40)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAllyThatHitsGivesItsSummonerHpBack()
        {
            await new Spec("An ally that disappears after hitting dies by its own hand and gives its partner 3% of its HP back")
                .GivenAsync(AnAllyWasCalled)
                .And(ThePartnerHas_Hp, 100)
                .WhenAsync(TheAllyHitsTheMonster)
                .Then(TheAllyShouldBeDeadByItsOwnHand)
                .And(ThePartnerShouldHave_Hp, 104)
                .And(TheHpShouldBeShownFlowingBack_, 4)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAllyThatNeverHitsDisappearsAfterFiveSeconds()
        {
            await new Spec("An ally that has not hit anything dies by its own hand five seconds after it appeared")
                .GivenAsync(AnAllyWasCalled)
                .And(_SecondsPass, 4)
                .AndAsync(TheMapTicks)
                .And(TheAllyShouldBeAlive)
                .And(_SecondsPass, 1)
                .WhenAsync(TheMapTicks)
                .Then(TheAllyShouldBeDeadByItsOwnHand)
                .And(ThePartnerShouldHave_Hp, 156)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADeadAllyLeavesTheMap()
        {
            await new Spec("A dead ally is taken off the map on the next tick")
                .GivenAsync(AnAllyWasCalled)
                .And(_SecondsPass, 5)
                .AndAsync(TheMapTicks)
                .WhenAsync(TheMapTicks)
                .Then(TheAllyShouldBeOffTheMap)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAllyGoesWithItsSummoner()
        {
            await new Spec("An ally whose partner is called back disappears")
                .GivenAsync(AnAllyWasCalled)
                .AndAsync(ThePartnerIsCalledBack)
                .WhenAsync(TheMapTicks)
                .Then(TheAllyShouldBeDeadByItsOwnHand)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAllysFallIsNoTimeSpaceKill()
        {
            await new Spec("An ally's death neither counts as a kill nor clears a time-space room")
                .GivenAsync(AnAllyWasCalled)
                .WhenAsync(TheTimeSpaceHearsTheAllyDied)
                .Then(TheTimeSpaceShouldNotHaveBeenAsked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BringingDownAnAllyRewardsNobody()
        {
            await new Spec("Damage on an ally earns its killer no experience")
                .GivenAsync(AnAllyWasCalled)
                .WhenAsync(TheAllyIsBroughtDownByThePlayer)
                .Then(NoExperienceShouldHaveBeenGiven)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillDropsItsTrapOnTheAimedCell()
        {
            await new Spec("A skill carrying type 69 subtype 1 drops its monster on the aimed cell, on the caster's side")
                .Given(ThePlayerStandsAt_, (short)8, (short)9)
                .And(TheChanceRollIs_, 99)
                .WhenAsync(ThePlayerCastsTheTrapSkill)
                .Then(ATrapShouldStandOnTheAimedCell)
                .And(TheTrapShouldBeOnThePlayersSide)
                .And(TheTrapShouldHaveThePlayersLevel)
                .And(TheTrapShouldHaveAppearedToTheMap)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnluckyCastDropsNoTrap()
        {
            await new Spec("A cast that rolls the card's chance or above drops nothing")
                .Given(TheTrapCardHas_PercentChance, 40)
                .And(TheChanceRollIs_, 40)
                .WhenAsync(ThePlayerCastsTheTrapSkill)
                .Then(NoTrapShouldBeOnTheMap)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(Trap, 44)]
        [DataRow(Cloud, 4)]
        [DataRow(Spider, 4)]
        public async Task ASummonThatNeverHitsStaysAsLongAsItsHpLast(short vnum, int staysFor)
        {
            await new Spec("A timed summon lives a second per five HP, or five seconds when it does not live by them")
                .GivenAsync(ThePlayerSummons_, vnum)
                .And(_SecondsPass, staysFor)
                .AndAsync(TheMapTicks)
                .And(TheSummon_ShouldBeAlive_, vnum, true)
                .And(_SecondsPass, 1)
                .WhenAsync(TheMapTicks)
                .Then(TheSummon_ShouldBeAlive_, vnum, false)
                .ExecuteAsync();
        }

        private void TheSummon_ShouldBeAlive_(short vnum, bool alive) =>
            Assert.AreEqual(alive, _map.EnumerateMonsters().Single(m => m.VNum == vnum).IsAlive);

        [TestMethod]
        public async Task AnExpiringTotemOwesNoBeatWhenItsSummonerHasFallen()
        {
            var buffs = World.Freeze<Mock<IBuffService>>();
            await ThePlayerSummons_(Totem);
            _SecondsPass(13);
            var player = Player;
            player.IsAlive = false;

            await TheMapTicks();

            TheSummon_ShouldBeAlive_(Totem, false);
            buffs.Verify(b => b.TickAsync(It.IsAny<IAliveEntity>()), Times.Never);
        }

        [TestMethod]
        public async Task AFailedLastBeatStillLetsTheTotemAndOtherSummonsLeave()
        {
            var buffs = World.Freeze<Mock<IBuffService>>();
            buffs.Setup(b => b.TickAsync(It.IsAny<IAliveEntity>())).ThrowsAsync(new InvalidOperationException());
            await ThePlayerSummons_(Totem);
            await ThePlayerSummons_(Cloud);
            _SecondsPass(13);

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(TheMapTicks);

            TheSummon_ShouldBeAlive_(Totem, false);
            TheSummon_ShouldBeAlive_(Cloud, false);
        }

        [TestMethod]
        [DataRow(Miniature, true, DisplayName = "one that walks fights")]
        [DataRow(Totem, false, DisplayName = "one that stands still leaves the monsters alone")]
        public async Task APeacefulSummonThatWearsAwayFightsOnlyWhenItWalks(short vnum, bool fights)
        {
            await new Spec("A summon that is peaceful in its data and wears away looks for enemies only when it can walk")
                .WhenAsync(ThePlayerSummons_, vnum)
                .Then(TheSummon_ShouldFight_, vnum, fights)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMiniatureKeepsItsOwnLevelAndCanMiss()
        {
            await new Spec("A miniature of Creation has the level of its own data, not its caster's, and its blows can miss")
                .WhenAsync(ThePlayerSummons_, Miniature)
                .Then(TheMiniatureShouldHaveLevel_, (byte)40)
                .And(TheMiniatureShouldNotAlwaysHit)
                .ExecuteAsync();
        }

        private MonsterComponentBundle SummonedMiniature() => _map.EnumerateMonsters().Single(m => m.VNum == Miniature);

        private void TheMiniatureShouldHaveLevel_(byte level)
        {
            Assert.AreNotEqual(level, Player.Level);
            Assert.AreEqual(level, SummonedMiniature().Level);
        }

        private void TheMiniatureShouldNotAlwaysHit() => Assert.AreEqual(0,
            World.UseReal<IBattleStatsProvider, BattleStatsProvider>().Create<IBattleStatsProvider>().GetStats(SummonedMiniature()).GuaranteedHitChance);

        private Task ThePlayerSummons_(short vnum) =>
            World.Create<ISummonService>().SetTrapsAsync(Player, new[]
            {
                new BCardDto { Type = BCardType.CardType.FalconSkill, SubType = 11, FirstData = 100, SecondData = vnum },
            }, AimedX, AimedY);

        private void TheSummon_ShouldFight_(short vnum, bool fights) =>
            Assert.AreEqual(fights, _map.EnumerateMonsters().Single(m => m.VNum == vnum).IsHostile);

        private int _trapChance = 100;

        private void TheTrapCardHas_PercentChance(int chance) => _trapChance = chance;

        private Task ThePlayerCastsTheTrapSkill() =>
            World.Create<ISummonService>().SetTrapsAsync(Player, new[]
            {
                new BCardDto
                {
                    Type = BCardType.CardType.FalconSkill, SubType = 11, FirstData = _trapChance, SecondData = Trap,
                },
            }, AimedX, AimedY);

        private List<MonsterComponentBundle> Traps() => _map.EnumerateMonsters().Where(m => m.VNum == Trap).ToList();

        private void ATrapShouldStandOnTheAimedCell()
        {
            var trap = Traps().Single();
            Assert.AreEqual((AimedX, AimedY), (trap.PositionX, trap.PositionY));
        }

        private void TheTrapShouldBeOnThePlayersSide()
        {
            var trap = Traps().Single();
            Assert.IsTrue(trap.FightsForPlayers());
            Assert.AreEqual(Player.Entity, trap.CreditedHandle());
        }

        private void TheTrapShouldHaveThePlayersLevel() => Assert.AreEqual(Player.Level, Traps().Single().Level);

        private void TheTrapShouldHaveAppearedToTheMap() =>
            Assert.AreEqual(Traps().Single().VisualId,
                _map.LastPackets.OfType<InPacket>().Single(i => i.VNum == Trap.ToString()).VisualId);

        private void NoTrapShouldBeOnTheMap() => Assert.AreEqual(0, Traps().Count);

        [TestMethod]
        public async Task AMineSkillPlantsItsMinesBesideThePlayer()
        {
            await new Spec("A skill carrying type 48 subtype 2 plants its three mines beside the player, on the player's side")
                .WhenAsync(ThePlayerCastsAMineSkill)
                .Then(_MinesShouldStandBesideThePlayer, 3)
                .And(TheMinesShouldHaveThePlayersLevel)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMineNeverMisses()
        {
            await new Spec("A blow of the player's mine always hits")
                .WhenAsync(ThePlayerCastsAMineSkill)
                .Then(TheMinesShouldAlwaysHit)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task AMineGoesForAnEnemyPlayer(bool hidden)
        {
            await new Spec("On a PvP map a mine strikes the enemy player beside it, not its owner, and leaves a hidden one alone")
                .GivenAsync(AnEnemyPlayerStandsBesideThePlayer_, hidden)
                .AndAsync(ThePlayerCastsAMineSkill)
                .WhenAsync(AMineTakesItsTurn)
                .Then(TheMineShouldHaveStruckTheEnemyPlayer_, !hidden)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABombCardPlantsNoMine()
        {
            await new Spec("A skill carrying type 48 subtype 1, the bomb, plants no mine")
                .WhenAsync(ThePlayerCastsABombSkill)
                .Then(_MinesShouldStandBesideThePlayer, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APartnersSummonSkillCallsAllies()
        {
            await new Spec("A partner's skill carrying type 26 subtype 2 calls its monster on the partner's side")
                .WhenAsync(ThePartnerCastsASummonSkill)
                .Then(TheSummonedShouldFightFor_, true)
                .And(TheSummonedShouldBeThePartners)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonstersSummonSkillCallsMonsters()
        {
            await new Spec("A monster's skill carrying type 26 subtype 2 calls its monster on the monsters' side")
                .WhenAsync(TheMonsterCastsASummonSkill)
                .Then(TheSummonedShouldFightFor_, false)
                .ExecuteAsync();
        }

        private static readonly BCardDto[] SummonSkill =
        [
            new() { Type = BCardType.CardType.Summons, SubType = 21, FirstData = 1, SecondData = MiniInferno },
        ];

        private Task ThePartnerCastsASummonSkill() => World.Create<ISummonService>().SummonAsync(Partner, SummonSkill);

        private Task TheMonsterCastsASummonSkill() => World.Create<ISummonService>().SummonAsync(_enemy, SummonSkill);

        private void TheSummonedShouldFightFor_(bool players)
        {
            var summoned = Allies().Single();
            Assert.AreEqual(players, summoned.FightsForPlayers());
            Assert.IsTrue(_map.LastPackets.OfType<InPacket>().Any(i => i.VisualId == summoned.VisualId));
        }

        private void TheSummonedShouldBeThePartners() => Assert.AreEqual(Partner.Entity, Allies().Single().Summoner()?.Entity);

        private Task ThePlayerCastsAMineSkill() => World.Create<ISummonService>().PlantMinesAsync(Player,
        [
            new BCardDto { Type = BCardType.CardType.SecondSpCard, SubType = 21, FirstData = 3, SecondData = FireMine },
        ]);

        private Task ThePlayerCastsABombSkill() => World.Create<ISummonService>().PlantMinesAsync(Player,
        [
            new BCardDto { Type = BCardType.CardType.SecondSpCard, SubType = 11, FirstData = 3, SecondData = FireMine },
        ]);

        private async Task AnEnemyPlayerStandsBesideThePlayer_(bool hidden)
        {
            _enemy.IsAlive = false;
            _map.IsPvp = true;
            _opponent = await World.CreateSessionAsync();
            var opponent = _opponent.Character;
            opponent.MapInstance = _map;
            opponent.PositionX = Player.PositionX;
            opponent.PositionY = Player.PositionY;
            opponent.Invisible = hidden;
        }

        private Task AMineTakesItsTurn() => Ai().TickAsync(Mines()[0]);

        private void TheMineShouldHaveStruckTheEnemyPlayer_(bool struck)
        {
            var (owner, opponent) = (Player.VisualId, _opponent.Character.VisualId);
            _battle.Verify(b => b.Hit(It.IsAny<IAliveEntity>(),
                It.Is<IAliveEntity>(t => t.VisualType == VisualType.Player && t.VisualId == opponent),
                It.IsAny<HitArguments>()), struck ? Times.Once : Times.Never);
            _battle.Verify(b => b.Hit(It.IsAny<IAliveEntity>(), It.Is<IAliveEntity>(t => t.VisualId == owner),
                It.IsAny<HitArguments>()), Times.Never);
        }

        private List<MonsterComponentBundle> Mines() =>
            _map.EnumerateMonsters().Where(m => m.VNum == FireMine).ToList();

        private void _MinesShouldStandBesideThePlayer(int count)
        {
            var mines = Mines();
            Assert.AreEqual(count, mines.Count);
            Assert.IsTrue(mines.TrueForAll(m => Math.Abs(m.PositionX - Player.PositionX) <= 1
                && Math.Abs(m.PositionY - Player.PositionY) <= 1));
            Assert.IsTrue(mines.TrueForAll(m => m.FightsForPlayers() && m.Summoner()?.Entity == Player.Entity));
            CollectionAssert.AreEquivalent(mines.Select(m => m.VisualId).ToList(),
                _map.LastPackets.OfType<InPacket>().Where(i => i.VNum == FireMine.ToString()).Select(i => i.VisualId).ToList());
        }

        private void TheMinesShouldAlwaysHit()
        {
            var stats = World.UseReal<IBattleStatsProvider, BattleStatsProvider>().Create<IBattleStatsProvider>();
            Assert.IsTrue(Mines().TrueForAll(m => stats.GetStats(m).GuaranteedHitChance == 100));
        }

        private void TheMinesShouldHaveThePlayersLevel() =>
            Assert.IsTrue(Mines().TrueForAll(m => m.Level == Player.Level));

        private void TheChanceRollIs_(int roll) => _random.Setup(r => r.Next(0, 100)).Returns(roll);

        private void TheAllyCountRollIs_(int count) => _random.Setup(r => r.Next(1, 4)).Returns(count);

        private Task ThePartnerAttacks() => World.Create<ISummonService>().SummonAlliesAsync(Partner);

        private async Task AnAllyWasCalled()
        {
            TheChanceRollIs_(0);
            TheAllyCountRollIs_(1);
            _random.Setup(r => r.Next(-1, 2)).Returns(0);
            await ThePartnerAttacks();
            _ally = Allies().Single();
        }

        private void ThePartnerStandsAt_(short x, short y)
        {
            var partner = Partner;
            partner.PositionX = x;
            partner.PositionY = y;
        }

        private void ThePlayerStandsAt_(short x, short y)
        {
            var player = Player;
            player.PositionX = x;
            player.PositionY = y;
        }

        private void ThePartnerHas_Hp(int hp)
        {
            var partner = Partner;
            partner.Hp = hp;
        }

        private void _SecondsPass(int seconds) => World.Clock.Advance(Duration.FromSeconds(seconds));

        private Task TheMapTicks() => World.Create<ISummonService>().TickAsync(_map);

        private Task ThePartnerIsCalledBack() => _partner.DespawnAsync(_map);

        private Task TheAllyTakesItsTurn() => Ai().TickAsync(_ally);

        private Task TheMonsterTakesItsTurn() => Ai().TickAsync(_enemy);

        private MonsterAi Ai()
        {
            World.Inject(_battle.Object);
            World.UseReal<IAggroService, AggroService>()
                .UseReal<IBuffService, BuffService>()
                .UseReal<GameObject.Services.PathfindingService.IPathfindingService, GameObject.Services.PathfindingService.PathfindingService>();
            World.Inject(new Mock<IMonsterChatterService>().Object);
            return World.Create<MonsterAi>();
        }

        private async Task TheAllyDeals_DamageToTheMonster(int damage)
        {
            World.Inject(ManaShieldMock.Shieldless());
            World.Freeze<Mock<IBattleStatsProvider>>()
                .Setup(s => s.GetStats(It.IsAny<IAliveEntity>())).Returns(new CombatStats());
            World.Freeze<Mock<IDamageCalculator>>()
                .Setup(c => c.Calculate(It.IsAny<CombatStats>(), It.IsAny<CombatStats>(), It.IsAny<SkillInfo>()))
                .Returns(new DamageResult(damage, SuPacketHitMode.SuccessAttack));
            await World.Create<HitQueue>().EnqueueAsync(new HitRequest(_ally, _enemy, BasicAttack(), true,
                new TaskCompletionSource<HitOutcome>(TaskCreationOptions.RunContinuationsAsynchronously), CancellationToken.None));
        }

        private Task TheAllyHitsTheMonster()
        {
            World.Freeze<Mock<ISkillResolver>>()
                .Setup(r => r.ResolveBasic(It.IsAny<IAliveEntity>())).Returns(BasicAttack());
            World.EveryHitLands(damage: 1446, mode: SuPacketHitMode.CriticalAttack);
            return World.Create<GameObject.Services.BattleService.BattleService>()
                .Hit(_ally, _enemy, new HitArguments { BasicAttack = true });
        }

        private Task TheTimeSpaceHearsTheAllyDied()
        {
            var ally = _ally;
            ally.IsAlive = false;
            _timeSpaces = World.Freeze<Mock<IScriptedInstanceService>>();
            return World.Create<TimeSpaceProgressHandler>().Handle(new EntityDiedEvent(_ally, _enemy));
        }

        private Task TheAllyIsBroughtDownByThePlayer()
        {
            _ally.HitList[Player.Entity] = 25;
            _experience = World.Freeze<Mock<IExperienceProgressionService>>();
            return World.Create<RewardService>().DistributeAsync(_ally, Player,
                new Dictionary<Arch.Core.Entity, int> { [Player.Entity] = 25 });
        }

        private static SkillInfo BasicAttack() =>
            new(0, 0, 10, 11, -1, 4869, 0, TargetHitType.SingleTargetHit, 1, 0, 0, 0, 0, []);

        private List<MonsterComponentBundle> Allies() =>
            _map.EnumerateMonsters().Where(m => m.VNum == MiniInferno).ToList();

        private void _AlliesShouldStandBesideThePartner(int count)
        {
            var allies = Allies();
            Assert.AreEqual(count, allies.Count);
            Assert.IsTrue(allies.TrueForAll(a => Math.Abs(a.PositionX - Partner.PositionX) <= 1
                && Math.Abs(a.PositionY - Partner.PositionY) <= 1));
            Assert.IsTrue(allies.TrueForAll(a => a.FightsForPlayers()));
        }

        private void TheAlliesShouldHaveThePartnersLevel() =>
            Assert.IsTrue(Allies().TrueForAll(a => a.Level == PartnerLevel));

        private void TheAlliesShouldHaveAppearedToTheMap()
        {
            var shown = _map.LastPackets.OfType<InPacket>().Where(i => i.VNum == MiniInferno.ToString()).ToList();
            CollectionAssert.AreEquivalent(Allies().Select(a => a.VisualId).ToList(), shown.Select(i => i.VisualId).ToList());
        }

        private void ThePlayerShouldNotBeAbleToAttackTheAlly() =>
            Assert.IsFalse(GameObject.Services.BattleService.Hostility.CanAttack(Player, _ally));

        private void TheAllyShouldNotBeAbleToAttackThePlayer() =>
            Assert.IsFalse(GameObject.Services.BattleService.Hostility.CanAttack(_ally, Player));

        private void TheAllyAndTheMonsterShouldBeAbleToAttackEachOther()
        {
            Assert.IsTrue(GameObject.Services.BattleService.Hostility.CanAttack(_ally, _enemy));
            Assert.IsTrue(GameObject.Services.BattleService.Hostility.CanAttack(_enemy, _ally));
        }

        private void TheAllyShouldHaveSwungAtTheMonster()
        {
            _battle.Verify(b => b.Hit(It.Is<IAliveEntity>(o => o.VisualId == _ally.VisualId),
                It.Is<IAliveEntity>(t => t.VisualType == VisualType.Monster && t.VisualId == _enemy.VisualId),
                It.IsAny<HitArguments>()), Times.Once());
            _battle.Verify(b => b.Hit(It.IsAny<IAliveEntity>(), It.Is<IAliveEntity>(t => t.VisualType == VisualType.Player),
                It.IsAny<HitArguments>()), Times.Never());
        }

        private void NobodyShouldHaveBeenSwungAt() =>
            _battle.Verify(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()), Times.Never());

        private void TheMonstersHitListShouldCredit_ToThePartner(int damage)
        {
            Assert.AreEqual(damage, _enemy.HitList[Partner.Entity]);
            Assert.IsFalse(_enemy.HitList.ContainsKey(_ally.Entity));
        }

        private void TheAllyShouldBeAlive() => Assert.IsTrue(_ally.IsAlive);

        private void TheAllyShouldBeDeadByItsOwnHand()
        {
            Assert.IsFalse(_ally.IsAlive);
            PacketAssert.AreEqual(new DiePacket
            {
                VisualType = VisualType.Monster,
                VisualId = _ally.VisualId,
                TargetVisualType = VisualType.Monster,
                TargetId = _ally.VisualId,
            }, _map.LastPackets.OfType<DiePacket>().Single());
        }

        private void TheAllyShouldBeOffTheMap() => Assert.AreEqual(0, Allies().Count);

        private void ThePartnerShouldHave_Hp(int hp) => Assert.AreEqual(hp, Partner.Hp);

        private void TheHpShouldBeShownFlowingBack_(int healed)
        {
            var flows = _map.LastPackets.OfType<EffTPacket>().ToList();
            Assert.AreEqual(2, flows.Count);
            foreach (var flow in flows)
            {
                PacketAssert.AreEqual(new EffTPacket
                {
                    VisualType = VisualType.Monster,
                    VisualId = _ally.VisualId,
                    TargetVisualType = VisualType.Npc,
                    TargetVisualId = Partner.VisualId,
                    EffectId = 4328,
                }, flow);
            }

            PacketAssert.AreEqual(new RcPacket
            {
                VisualType = VisualType.Npc,
                VisualId = Partner.VisualId,
                HealAmount = healed,
            }, _map.LastPackets.OfType<RcPacket>().Single());
        }

        private void TheTimeSpaceShouldNotHaveBeenAsked() =>
            _timeSpaces.Verify(s => s.GetRun(It.IsAny<Guid>()), Times.Never());

        private void NoExperienceShouldHaveBeenGiven() =>
            _experience.Verify(s => s.AddExperienceAsync(
                It.IsAny<PlayerComponentBundle>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(),
                It.IsAny<int>()), Times.Never());
    }
}
