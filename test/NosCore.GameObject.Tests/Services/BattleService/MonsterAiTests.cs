//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.BattleService.MonsterBehaviours;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.PathfindingService;
using NosCore.GameObject.Services.SkillService;
using NosCore.PathFinder.Interfaces;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // Ticks a real monster on the shared test map (walkable: all of rows 0, 4 and 5, and x >= 4 on
    // every row) with a real aggro service and pathfinder, a fixed clock and a battle service
    // that only records the swings.
    [TestClass]
    public class MonsterAiTests
    {
        private TestWorld World;
        private ClientSession _session;
        private MapInstance _map;
        private Mock<IBattleService> _battle;
        private AggroService _aggro;
        private Mock<IMonsterChatterService> _chatter;
        private Mock<IRandomProvider> _random;
        private Mock<INpcCombatCatalog> _catalog;
        private MonsterAi _ai;
        private BuffService _buffs;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _map = World.GetBaseMap(0);
            _session.Character.MapInstance = _map;
            _map.Map = TestMap();

            _battle = new Mock<IBattleService>();
            AcceptSwings(true);
            _aggro = World.Create<AggroService>();
            _chatter = new Mock<IMonsterChatterService>();
            _random = new Mock<IRandomProvider>();
            _catalog = EmptyCatalog();
            _buffs = World.Create<BuffService>();
            World.Inject(_battle.Object);
            World.Inject<IAggroService>(_aggro);
            World.Inject(_chatter.Object);
            World.Inject<IBuffService>(_buffs);
            _ai = Ai();
        }

        private static Mock<INpcCombatCatalog> EmptyCatalog()
        {
            var catalog = new Mock<INpcCombatCatalog>();
            catalog.Setup(c => c.GetNpcBCards(It.IsAny<short>())).Returns([]);
            catalog.Setup(c => c.GetSkills(It.IsAny<short>())).Returns([]);
            catalog.Setup(c => c.GetSkillBCards(It.IsAny<short>())).Returns([]);
            return catalog;
        }

        private MonsterAi Ai(INpcCombatCatalog? catalog = null, IRandomProvider? random = null,
            ISkillCatalog? skills = null, IPathfindingService? pathfinding = null)
        {
            World.Inject(catalog ?? _catalog.Object);
            World.Inject(random ?? _random.Object);
            World.Inject(skills ?? new SkillCatalog([]));
            World.Inject(pathfinding ?? World.Create<GameObject.Services.PathfindingService.PathfindingService>());
            return World.Create<MonsterAi>();
        }

        [TestMethod]
        public async Task ABehaviourSlottedBeforeTheAttackTakesTheTurnFromIt()
        {
            var boss = new Mock<IMonsterBehaviour>();
            boss.Setup(b => b.Order).Returns(850);
            boss.Setup(b => b.RunAsync(It.IsAny<INonPlayableEntity>(), It.IsAny<IAliveEntity?>()))
                .ReturnsAsync(BehaviourOutcome.Driven);
            World.Inject<IEnumerable<IMonsterBehaviour>>(World.Create<IEnumerable<IMonsterBehaviour>>().Append(boss.Object).ToList());
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 2);

            var acted = await World.Create<MonsterAi>().TickAsync(monster);

            Assert.IsTrue(acted);
            boss.Verify(b => b.RunAsync(It.IsAny<INonPlayableEntity>(), It.Is<IAliveEntity?>(t => t != null && t.VisualType == VisualType.Player)), Times.Once);
            SwingsAtThePlayer(Times.Never());
        }

        [TestMethod]
        [DataRow(FactionType.Demon, true)]
        [DataRow(FactionType.Angel, false)]
        [DataRow(FactionType.Neutral, false)]
        public async Task ACommanderAttacksOnlyTheOtherSidesCommander(FactionType otherSide, bool attacks)
        {
            var commander = _map.PlaceNpc(CommanderOf(FactionType.Angel), 4, 1);
            var other = _map.PlaceNpc(CommanderOf(otherSide), 4, 2);

            await _ai.TickAsync(commander);

            _battle.Verify(b => b.Hit(It.Is<IAliveEntity>(o => o.VisualId == commander.VisualId),
                It.Is<IAliveEntity>(t => t.VisualId == other.VisualId), It.IsAny<HitArguments>()), attacks ? Times.Once() : Times.Never());
        }

        [TestMethod]
        public async Task AMonsterOfASideLeavesAPlayerWhoJoinsItAlone()
        {
            var monster = SpawnMonster(4, 1, m => m.Faction = FactionType.Angel);
            PlacePlayer(4, 2);
            _session.Character.Faction = FactionType.Demon;
            await _ai.TickAsync(monster);
            Assert.IsTrue(_aggro.Current(monster).HasTarget);

            _session.Character.Faction = FactionType.Angel;
            await _ai.TickAsync(monster);

            Assert.IsFalse(_aggro.Current(monster).HasTarget);
        }

        private static NpcMonsterDto CommanderOf(FactionType faction) =>
            new() { NpcMonsterVNum = 2, MaxHp = 100, Level = 99, IsHostile = true, NoticeRange = 12, BasicRange = 2, BasicHitChance = 5, Faction = faction };

        [TestMethod]
        public async Task HostileMonsterAttacksAPlayerWithinReach()
        {
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 2);

            var acted = await _ai.TickAsync(monster);

            Assert.IsTrue(acted);
            SwingsAtThePlayer(Times.Once());
        }

        [TestMethod]
        public async Task BothEarthwormsNoticeThePlayerAtTheDeepCaveEntranceButOnlyOneGetsAClearShot()
        {
            SetUpDeepCaveCover();
            var north = Earthworm(10, 4);
            var south = Earthworm(11, 13);
            PlacePlayer(6, 8);

            for (var second = 0; second < 15; second++)
            {
                await _ai.TickAsync(north);
                await _ai.TickAsync(south);
                World.Clock.Advance(Duration.FromSeconds(1));
            }

            AlertedBy(north);
            AlertedBy(south);
            SwingsAtThePlayer(Times.Never());

            PlacePlayer(9, 9);
            await _ai.TickAsync(north);
            await _ai.TickAsync(south);

            SwingsAtThePlayerFrom(north, Times.Once());
            SwingsAtThePlayerFrom(south, Times.Never());
        }

        [TestMethod]
        public async Task TheDeepCaveEarthwormStopsStrikingWhenThePlayerStepsBackBehindThePillar()
        {
            SetUpDeepCaveCover();
            var worm = Earthworm(22, 27);
            PlacePlayer(27, 27);

            await _ai.TickAsync(worm);

            AlertedBy(worm);
            Assert.AreEqual(_session.Character.VisualId, _aggro.Current(worm).TargetVisualId);
            SwingsAtThePlayer(Times.Never());

            PlacePlayer(24, 25);
            await _ai.TickAsync(worm);
            SwingsAtThePlayerFrom(worm, Times.Once());

            PlacePlayer(27, 27);
            World.Clock.Advance(Duration.FromSeconds(3));
            await _ai.TickAsync(worm);
            SwingsAtThePlayerFrom(worm, Times.Once());
        }

        private void SetUpDeepCaveCover()
        {
            _map.Map = new GameObject.Map.Map { MapId = 0, NameI18NKey = "syntheticCover", Data = [28, 0, 28, 0, .. new byte[28 * 28]] };
            BlockSight(8, 6);
            BlockSight(10, 12);
            BlockSight(24, 27);
        }

        private void BlockSight(int x, int y, byte cell = 3) => _map.Map.Data[4 + y * _map.Map.Width + x] = cell;

        private MonsterComponentBundle Earthworm(short x, short y) => _map.SpawnMonster(Template(m =>
        {
            m.NpcMonsterVNum = 396;
            m.NoticeRange = 8;
            m.BasicRange = 7;
            m.CanWalk = false;
        }), x, y, isMoving: false);

        private void AlertedBy(MonsterComponentBundle monster) =>
            PacketAssert.AreEqual(new EffectPacket { EffectType = VisualType.Monster, VisualEntityId = monster.VisualId, Id = 5000 },
                _session.LastPackets.OfType<EffectPacket>().Single(p => p.VisualEntityId == monster.VisualId));

        [TestMethod]
        [DataRow((byte)0, false, (short)6, 1)]
        [DataRow((byte)0, false, (short)7, 0)]
        [DataRow((byte)0, true, (short)6, 0)]
        [DataRow((byte)2, false, (short)6, 0)]
        public async Task AMonsterBehindAWallCanCallItsSummonsWithinReachButCannotStrike(
            byte slot, bool directDamage, short playerY, int casts)
        {
            var monster = SpawnMonster(4, 0, m => { m.BasicRange = 6; m.NoticeRange = 7; m.CanWalk = false; });
            _catalog.Setup(c => c.GetNpcBCards(1)).Returns([new BCardDto
            {
                Slot = slot, Type = BCardEffect.SummonsSummons.Type(), SubType = BCardEffect.SummonsSummons.SubType(),
                FirstData = 1, SecondData = 231,
            }]);
            if (directDamage)
            {
                InModeWith(monster, BCardEffect.ModeDirectDamage);
            }

            BlockSight(4, 3);
            PlacePlayer(4, playerY);

            await _ai.TickAsync(monster);

            _battle.Verify(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(),
                It.Is<HitArguments>(a => a.BasicAttack)), Times.Exactly(casts));
        }

        [TestMethod]
        [DataRow(true, (byte)4, 0, 1)]
        [DataRow(false, (byte)4, 1, 0)]
        [DataRow(true, (byte)1, 0, 0)]
        public async Task OnlyABlockedShotInRangeMakesTheMonsterTryItsNextSkill(
            bool covered, byte range, int shots, int areaCasts)
        {
            var random = new Mock<IRandomProvider>();
            random.Setup(r => r.Next(0, 2)).Returns(1);
            var ai = AiWithSkills(
                [new() { SkillVNum = 425, Range = range, MpCost = 30 },
                    new() { SkillVNum = 491, TargetType = SkillReach.SelfSkill, HitType = 1, TargetRange = 4 }],
                [new() { NpcMonsterVNum = 1, SkillVNum = 425, Rate = 100 },
                    new() { NpcMonsterVNum = 1, SkillVNum = 491, Rate = 100 }], random: random);
            var monster = SpawnMonster(4, 1, m => m.CanWalk = false);
            if (covered)
            {
                BlockSight(4, 2);
            }
            PlacePlayer(4, 3);

            await ai.TickAsync(monster);

            CastsSkill(425, Times.Exactly(shots));
            CastsSkill(491, Times.Exactly(areaCasts));
            Assert.AreEqual(50 - 30 * shots, monster.Mp);
        }

        [TestMethod]
        public async Task AMonstersSingleHitSelfSkillWithAnAreaNeedsAClearLineToItsTarget()
        {
            var ai = AiWithSkill(new SkillDto
            {
                SkillVNum = 681, TargetType = SkillReach.SelfSkill, HitType = (byte)TargetHitType.SingleTargetHit, Range = 4, TargetRange = 5,
            });
            var monster = SpawnMonster(4, 1, m => m.CanWalk = false);
            BlockSight(4, 3);
            PlacePlayer(4, 5);

            await ai.TickAsync(monster);
            CastsSkill(681, Times.Never());

            PlacePlayer(6, 4);
            await ai.TickAsync(monster);
            CastsSkill(681, Times.Once());
        }

        [TestMethod]
        [DataRow((byte)2, DisplayName = "Walkable cell blocking sight")]
        [DataRow((byte)3, DisplayName = "Solid wall")]
        public async Task AMonsterMovesForAClearShotBeforeSpendingAnOrderedSkill(byte obstruction)
        {
            var ai = AiWithSkill(new SkillDto { SkillVNum = 425, CastId = 2, Range = 5, MpCost = 30 });
            var monster = SpawnMonster(4, 1);
            monster.OrderedSkill = 425;
            BlockSight(4, 3, obstruction);
            PlacePlayer(4, 6);

            await ai.TickAsync(monster);

            CastsSkill(425, Times.Never());
            Assert.AreEqual(50, monster.Mp);
            Assert.AreEqual((short)425, monster.OrderedSkill);
            Assert.IsTrue(_map.Map.HasLineOfSight(monster.PositionX, monster.PositionY, 4, 6));
            Assert.IsTrue(World.DistanceCalculator.GetDistance((monster.PositionX, monster.PositionY), (4, 6)) >= 2);

            await ai.TickAsync(monster);

            CastsSkill(425, Times.Once());
            Assert.AreEqual(20, monster.Mp);
            Assert.IsNull(monster.OrderedSkill);
        }

        [TestMethod]
        public async Task AMonsterWhoseModeForbidsAttackingDoesNotSwing()
        {
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 2);
            InModeWith(monster, BCardEffect.SpecialAttackNoAttack);

            await _ai.TickAsync(monster);

            SwingsAtThePlayer(Times.Never());
        }

        [TestMethod]
        public async Task AModeCanShortenTheReachOfTheBlow()
        {
            var monster = SpawnMonster(4, 1, m => m.BasicRange = 6);
            PlacePlayer(4, 5);
            InModeWith(monster, BCardEffect.ModeRange);

            await _ai.TickAsync(monster);

            SwingsAtThePlayer(Times.Never());
        }

        private void InModeWith(MonsterComponentBundle monster, BCardEffect effect)
        {
            monster.Morph = 462;
            _catalog.Setup(c => c.GetModeBCards(monster.NpcMonster.NpcMonsterVNum)).Returns(new[]
            {
                new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = 1 },
            });
        }

        [TestMethod]
        public async Task HostileMonsterChasesAPlayerOutOfReachWithoutSwinging()
        {
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 5);

            var acted = await _ai.TickAsync(monster);

            Assert.IsTrue(acted);
            SwingsAtThePlayer(Times.Never());
            Assert.AreEqual((short)4, monster.PositionY, "Speed / 2 = 3 cells: (4,1) -> (4,4)");
        }

        [TestMethod]
        public async Task AFightingMonsterShoutsOnEveryTickItsChatterRollComesUp()
        {
            _random.Setup(r => r.Next(0, 67)).Returns(0);
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 5);

            await _ai.TickAsync(monster);
            await _ai.TickAsync(monster);

            ShoutsFrom(monster, Times.Exactly(2));
        }

        [TestMethod]
        public async Task AFightingMonsterStaysQuietWhileItsChatterRollMisses()
        {
            _random.Setup(r => r.Next(0, 67)).Returns(1);
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 5);

            await _ai.TickAsync(monster);

            Assert.IsTrue(_aggro.Current(monster).HasTarget);
            ShoutsFrom(monster, Times.Never());
        }

        [TestMethod]
        public async Task MonstersThatNoticeOnTheSameTickRollTheirChatterSeparately()
        {
            _random.SetupSequence(r => r.Next(0, 67)).Returns(0).Returns(17);
            var (first, second) = SpawnGroup(GroupAttackType.None, m => m.IsHostile = true, m => m.IsHostile = true);
            PlacePlayer(6, 3);

            await _ai.TickAsync(first);
            await _ai.TickAsync(second);

            Assert.IsTrue(_aggro.Current(first).HasTarget);
            Assert.IsTrue(_aggro.Current(second).HasTarget);
            ShoutsFrom(first, Times.Once());
            ShoutsFrom(second, Times.Never());
        }

        [TestMethod]
        public async Task AMonsterWithoutATargetNeverShouts()
        {
            _random.Setup(r => r.Next(0, 67)).Returns(0);
            var monster = SpawnMonster(4, 1, m => m.NoticeRange = 2);
            PlacePlayer(4, 5);

            await _ai.TickAsync(monster);

            _chatter.Verify(c => c.ShoutAsync(It.IsAny<INonPlayableEntity>()), Times.Never());
        }

        [TestMethod]
        public async Task AHostileMonsterShowsThePlayerItNoticesAnExclamationMark()
        {
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 5);

            await _ai.TickAsync(monster);

            PacketAssert.AreEqual(new EffectPacket { EffectType = VisualType.Monster, VisualEntityId = monster.VisualId, Id = 5000 },
                _session.LastPackets.OfType<EffectPacket>().Single());
        }

        [TestMethod]
        [DataRow((short)2, (short)5, true)]
        [DataRow((short)5, (short)2, false)]
        public async Task AHostileMonsterTurnsOnWhicheverOfAPlayerAndTheirPetIsCloser(short petY, short playerY, bool onThePet)
        {
            var petId = await PlacePetAsync(4, petY);
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, playerY);

            await _ai.TickAsync(monster);

            Assert.AreEqual(onThePet ? petId : _session.Character.VisualId, _aggro.Current(monster).TargetVisualId);
            PacketAssert.AreEqual(new EffectPacket { EffectType = VisualType.Monster, VisualEntityId = monster.VisualId, Id = 5000 },
                _session.LastPackets.OfType<EffectPacket>().Single());
        }

        [TestMethod]
        public async Task AHostileMonsterDoesNotNoticeThePetOfAHiddenPlayer()
        {
            await PlacePetAsync(4, 2);
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 5);
            _session.Character.Invisible = true;

            await _ai.TickAsync(monster);

            Assert.IsFalse(_aggro.Current(monster).HasTarget);
        }

        [TestMethod]
        public async Task AMonsterFlaggedWithoutAnAggressiveIconNoticesThePlayerSilently()
        {
            var monster = SpawnMonster(4, 1, m => m.NoAggresiveIcon = true);
            PlacePlayer(4, 5);

            await _ai.TickAsync(monster);

            Assert.IsTrue(_aggro.Current(monster).HasTarget);
            Assert.IsFalse(_session.LastPackets.OfType<EffectPacket>().Any());
        }

        [TestMethod]
        public async Task AMonsterAlreadyFightingThePlayerDoesNotShowTheMarkAgain()
        {
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 5);

            await _ai.TickAsync(monster);
            await _ai.TickAsync(monster);

            Assert.AreEqual(1, _session.LastPackets.OfType<EffectPacket>().Count());
        }

        [TestMethod]
        public async Task AMonsterPoundingAPlayerWhoNeverHitsBackDoesNotNoticeThemAgain()
        {
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 2);

            for (var tick = 0; tick < 15; tick++)
            {
                await _ai.TickAsync(monster);
                World.Clock.Advance(Duration.FromSeconds(2));
            }

            Assert.AreEqual(1, _session.LastPackets.OfType<EffectPacket>().Count());
            Assert.IsTrue(_aggro.Current(monster).HasTarget);
        }

        [TestMethod]
        public async Task AGuardianDoesNotNoticeAPlayerOfItsOwnSide()
        {
            var monster = SpawnMonster(4, 1, m => m.Faction = FactionType.Angel);
            _session.Character.Faction = FactionType.Angel;
            PlacePlayer(4, 2);

            await _ai.TickAsync(monster);

            Assert.IsFalse(_aggro.Current(monster).HasTarget);
            SwingsAtThePlayer(Times.Never());
        }

        [TestMethod]
        public async Task AGuardianNoticesAPlayerOfTheOtherSide()
        {
            var monster = SpawnMonster(4, 1, m => m.Faction = FactionType.Angel);
            _session.Character.Faction = FactionType.Demon;
            PlacePlayer(4, 2);

            await _ai.TickAsync(monster);

            SwingsAtThePlayer(Times.Once());
        }

        [TestMethod]
        public async Task HostileMonsterIgnoresAPlayerBeyondItsNoticeRange()
        {
            var monster = SpawnMonster(4, 1, m => m.NoticeRange = 2);
            PlacePlayer(4, 5);

            var acted = await _ai.TickAsync(monster);

            Assert.IsFalse(acted);
            SwingsAtThePlayer(Times.Never());
            Assert.AreEqual((short)1, monster.PositionY);
        }

        [TestMethod]
        public async Task HostileMonsterDoesNotNoticeAPlayerWhoIsStillArriving()
        {
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 2);
            _session.Character.IsChangingMapInstance = true;

            Assert.IsFalse(await _ai.TickAsync(monster));
            SwingsAtThePlayer(Times.Never());
        }

        [TestMethod]
        public async Task HostileMonsterDoesNotNoticeAHiddenPlayer()
        {
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 2);
            _session.Character.Invisible = true;

            Assert.IsFalse(await _ai.TickAsync(monster));
            SwingsAtThePlayer(Times.Never());
        }

        [TestMethod]
        public async Task AMonsterLosesAPlayerWhoHides()
        {
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 2);
            _aggro.Engage(monster, _session.Character);
            _session.Character.Invisible = true;

            await _ai.TickAsync(monster);

            Assert.IsFalse(_aggro.Current(monster).HasTarget);
            SwingsAtThePlayer(Times.Never());
        }

        [TestMethod]
        public async Task AMonsterThatSeesHiddenThingsStillAttacksAHiddenPlayer()
        {
            var catalog = EmptyCatalog();
            catalog.Setup(c => c.GetNpcBCards(It.IsAny<short>())).Returns(new List<BCardDto>
            {
                new()
                {
                    Type = BCardEffect.SpecialActionsSeeHiddenThings.Type(),
                    SubType = BCardEffect.SpecialActionsSeeHiddenThings.SubType()
                }
            });
            catalog.Setup(c => c.GetSkills(It.IsAny<short>())).Returns(new List<NpcMonsterSkillDto>());
            var ai = Ai(catalog: catalog.Object, random: new Mock<IRandomProvider>().Object);
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 2);
            _session.Character.Invisible = true;

            await ai.TickAsync(monster);

            SwingsAtThePlayer(Times.Once());
        }

        private Task HoldAsync(BCardEffect effect) =>
            _buffs.ApplyAsync(_session.Character, new CardDto { CardId = 30, Duration = 600 },
                [new BCardDto { Type = effect.Type(), SubType = effect.SubType() }], null);

        [TestMethod]
        public async Task APlayerMonstersIgnoreIsOnlyFoughtOnceItAttacks()
        {
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 2);
            await HoldAsync(BCardEffect.SpecialBehaviourMonstersIgnoreUntilAttacked);

            Assert.IsFalse(await _ai.TickAsync(monster));
            SwingsAtThePlayer(Times.Never());

            _aggro.Engage(monster, _session.Character);

            Assert.IsTrue(await _ai.TickAsync(monster));
            SwingsAtThePlayer(Times.Once());
        }

        [TestMethod]
        [DataRow((short)332, false)]
        [DataRow((short)333, true)]
        public async Task AMonsterDoesNotNoticeTheWearerOfTheAmuletThatFoolsIt(short worn, bool noticed)
        {
            World.Inject(new List<ItemTargetMonsterDto> { new() { ItemVNum = 332, NpcMonsterVNum = 1 } });
            var ai = Ai();
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 2);
            _session.Character.Hold(new WearableInstance(new Item
            {
                VNum = worn, Type = NoscorePocketType.Equipment, EquipmentSlot = EquipmentType.Amulet,
            }, NullLogger<WearableInstance>.Instance, World.LogLanguageLocalizer) { Amount = 1 }, NoscorePocketType.Wear, (short)EquipmentType.Amulet);

            Assert.AreEqual(noticed, await ai.TickAsync(monster));

            _aggro.Engage(monster, _session.Character);

            Assert.IsTrue(await ai.TickAsync(monster));
        }

        [TestMethod]
        public async Task APlayerUnseenBeyondFiveSpacesIsNoticedOnlyWithinThem()
        {
            var monster = SpawnMonster(4, 1, m => m.NoticeRange = 10);
            PlacePlayer(4, 8);
            await HoldAsync(BCardEffect.QuestInvisibleBeyondFiveSpaces);

            Assert.IsFalse(await _ai.TickAsync(monster));

            PlacePlayer(4, 2);

            Assert.IsTrue(await _ai.TickAsync(monster));
        }

        [TestMethod]
        public async Task PeacefulMonsterIgnoresAPlayerUntilItIsThreatened()
        {
            var monster = SpawnMonster(4, 1, m => m.IsHostile = false);
            PlacePlayer(4, 2);

            Assert.IsFalse(await _ai.TickAsync(monster));
            SwingsAtThePlayer(Times.Never());

            _aggro.Engage(monster, _session.Character);

            Assert.IsTrue(await _ai.TickAsync(monster));
            SwingsAtThePlayer(Times.Once());
        }

        [TestMethod]
        public async Task AHostileMonsterSummonedPassiveIgnoresAPlayerUntilItIsThreatened()
        {
            var monster = _map.SummonMonster(Template(), 4, 1, isHostile: false);
            PlacePlayer(4, 2);

            Assert.IsFalse(await _ai.TickAsync(monster));
            SwingsAtThePlayer(Times.Never());

            _aggro.Engage(monster, _session.Character);

            Assert.IsTrue(await _ai.TickAsync(monster));
            SwingsAtThePlayer(Times.Once());
        }

        [TestMethod]
        public async Task APeacefulMonsterSummonedHostileAttacksAPlayerWithinReach()
        {
            var monster = _map.SummonMonster(Template(m => m.IsHostile = false), 4, 1, isHostile: true);
            PlacePlayer(4, 2);

            Assert.IsTrue(await _ai.TickAsync(monster));
            SwingsAtThePlayer(Times.Once());
        }

        [TestMethod]
        public async Task APeacefulMonsterSpawnedWithoutAskingStaysPeaceful()
        {
            var monster = _map.SpawnMonster(Template(m => m.IsHostile = false), 4, 1, false);
            PlacePlayer(4, 2);

            Assert.IsFalse(await _ai.TickAsync(monster));
            SwingsAtThePlayer(Times.Never());
        }

        [TestMethod]
        public async Task AHostileNpcAttacksAMonsterWithinReach()
        {
            var monster = _map.SummonMonster(Template(m => m.IsHostile = false), 4, 1, isHostile: false);
            _map.LoadNpcs(
                new List<MapNpcDto> { new() { MapNpcId = 300, MapId = 0, MapX = 4, MapY = 2, VNum = 2 } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(
                    new List<NpcMonsterDto> { Template(m => m.NpcMonsterVNum = 2) }));
            var guard = _map.EnumerateNpcs().Single();

            Assert.IsTrue(await _ai.TickAsync(guard));
            var monsterId = monster.VisualId;
            _battle.Verify(b => b.Hit(It.Is<IAliveEntity>(e => e.VisualType == VisualType.Npc),
                It.Is<IAliveEntity>(t => t.VisualType == VisualType.Monster && t.VisualId == monsterId),
                It.IsAny<HitArguments>()), Times.Once());
        }

        [TestMethod]
        public async Task AMonsterHitByANosMateFightsBack()
        {
            var monster = SpawnMonster(4, 1, m => m.IsHostile = false);
            PlacePlayer(4, 5);
            var pet = TestMates.Pet(_session.Character.CharacterId);
            _session.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(_session.Character, _map, 4, 2, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());

            _aggro.Engage(monster, pet.Entity.NotNull());

            Assert.IsTrue(await _ai.TickAsync(monster));
            var petId = pet.MateTransportId;
            _battle.Verify(b => b.Hit(It.IsAny<IAliveEntity>(), It.Is<IAliveEntity>(t => t.VisualId == petId),
                It.IsAny<HitArguments>()), Times.Once());
        }

        [TestMethod]
        public async Task TheBlowThatKnocksANosMateOutStillStartsTheCooldown()
        {
            var monster = SpawnMonster(4, 1, m => m.IsHostile = false);
            PlacePlayer(4, 5);
            var pet = TestMates.Pet(_session.Character.CharacterId);
            _session.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(_session.Character, _map, 4, 2, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            _aggro.Engage(monster, pet.Entity.NotNull());
            _battle.Setup(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()))
                .Returns(async () =>
                {
                    await pet.DespawnAsync(_map);
                    return true;
                });

            await _ai.TickAsync(monster);

            var cooldowns = _map.EcsWorld.TryGetComponent<SkillCooldownComponent>(monster.Entity).NotNull();
            Assert.IsNotEmpty(cooldowns.NextUsableAt);
        }

        [TestMethod]
        [DataRow(MapInstanceType.BaseMapInstance, 0)]
        [DataRow(MapInstanceType.TimeSpaceInstance, 1)]
        public async Task AHostileMonsterGoesForAnNpcOnlyInsideAnInstance(MapInstanceType type, int swings)
        {
            _map.MapInstanceType = type;
            var monster = SpawnMonster(4, 1, m => m.NoticeRange = 5);
            _map.LoadNpcs(
                new List<MapNpcDto> { new() { MapNpcId = 200, MapId = 0, MapX = 4, MapY = 2, VNum = 2 } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(
                    new List<NpcMonsterDto> { new() { NpcMonsterVNum = 2, MaxHp = 100, Level = 5 } }));

            await _ai.TickAsync(monster);

            _battle.Verify(b => b.Hit(It.IsAny<IAliveEntity>(),
                It.Is<IAliveEntity>(t => t.VisualType == VisualType.Npc && t.VisualId == 200),
                It.IsAny<HitArguments>()), Times.Exactly(swings));
        }

        [TestMethod]
        public async Task AMonsterFightsBackAnNpcSharingItsId()
        {
            var monster = SpawnMonster(4, 1, m => m.IsHostile = false);
            _map.LoadNpcs(
                new List<MapNpcDto> { new() { MapNpcId = 200, MapId = 0, MapX = 4, MapY = 2, VNum = 2 } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(
                    new List<NpcMonsterDto> { new() { NpcMonsterVNum = 2, MaxHp = 100, Level = 5 } }));
            var guard = _map.EnumerateNpcs().Single();

            _aggro.Engage(monster, guard);

            Assert.IsTrue(await _ai.TickAsync(monster));
            _battle.Verify(b => b.Hit(It.IsAny<IAliveEntity>(),
                It.Is<IAliveEntity>(t => t.VisualType == VisualType.Npc && t.VisualId == 200),
                It.IsAny<HitArguments>()), Times.Once());
        }

        [TestMethod]
        [DataRow(true, 1)]
        [DataRow(false, 0)]
        public async Task AnNpcOfAPeacefulKindGoesForAMonsterOnlyAsAnAlly(bool ally, int swings)
        {
            var monster = SpawnMonster(4, 1, m => m.IsHostile = false);
            var npc = _map.SummonNpc(new NpcMonsterDto
            {
                NpcMonsterVNum = 2, MaxHp = 100, Level = 5, NoticeRange = 5, BasicRange = 1, BasicCooldown = 10,
                CanWalk = true, Speed = 6
            }, 4, 2);
            npc.IsHostile = ally;

            await _ai.TickAsync(npc);

            _battle.Verify(b => b.Hit(It.IsAny<IAliveEntity>(),
                It.Is<IAliveEntity>(t => t.VisualType == VisualType.Monster && t.VisualId == monster.VisualId),
                It.IsAny<HitArguments>()), Times.Exactly(swings));
        }

        [TestMethod]
        [DataRow(true, true, 39, true, DisplayName = "A newcomer marches on a fighting NPC out of its sight")]
        [DataRow(true, true, 40, false, DisplayName = "Most newcomers stay")]
        [DataRow(true, false, 0, false, DisplayName = "An NPC that does not fight draws nobody")]
        [DataRow(false, true, 0, false, DisplayName = "A monster that has been there a while stays")]
        public async Task AMonsterThatJustAppearedMayMarchOnAFightingNpc(bool newcomer, bool fighting, int roll, bool marches)
        {
            _random.Setup(r => r.Next(0, 100)).Returns(roll);
            var monster = SpawnMonster(4, 1, m => m.NoticeRange = 2);
            monster.IsNewcomer = newcomer;
            var npc = _map.SummonNpc(new NpcMonsterDto { NpcMonsterVNum = 2, MaxHp = 100, Level = 5 }, 4, 8);
            npc.IsHostile = fighting;

            await _ai.TickAsync(monster);

            Assert.AreEqual(marches, _aggro.Current(monster).HasTarget);
        }

        [TestMethod]
        public async Task AMonsterWeighsTheMarchOnlyOnce()
        {
            _random.Setup(r => r.Next(0, 100)).Returns(99);
            var monster = SpawnMonster(4, 1, m => m.NoticeRange = 2);
            monster.IsNewcomer = true;
            var npc = _map.SummonNpc(new NpcMonsterDto { NpcMonsterVNum = 2, MaxHp = 100, Level = 5 }, 4, 8);
            npc.IsHostile = true;
            await _ai.TickAsync(monster);

            _random.Setup(r => r.Next(0, 100)).Returns(0);
            await _ai.TickAsync(monster);

            Assert.IsFalse(_aggro.Current(monster).HasTarget);
        }

        [TestMethod]
        [DataRow((short)0, 900)]
        [DataRow((short)4, 900)]
        [DataRow((short)8, 1800)]
        [DataRow((short)9, 2100)]
        [DataRow((short)10, 2100)]
        [DataRow((short)12, 2700)]
        [DataRow((short)20, 4200)]
        public async Task ASwingIsRepeatedOnTheFirstMapTickAfterItsCooldown(short cooldown, int milliseconds)
        {
            var mapTick = (int)MapLifeLoop.TickLength.TotalMilliseconds;
            var monster = SpawnMonster(4, 1, m => m.BasicCooldown = cooldown);
            PlacePlayer(4, 2);

            await _ai.TickAsync(monster);
            for (var elapsed = mapTick; elapsed < milliseconds; elapsed += mapTick)
            {
                World.Clock.Advance(Duration.FromMilliseconds(mapTick));
                await _ai.TickAsync(monster);
            }
            SwingsAtThePlayer(Times.Once());

            World.Clock.Advance(Duration.FromMilliseconds(mapTick));
            await _ai.TickAsync(monster);
            SwingsAtThePlayer(Times.Exactly(2));
        }

        [TestMethod]
        public async Task ACardThatShortensTheAttackTimeSwingsSooner()
        {
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 2);
            await _buffs.ApplyAsync(monster, new CardDto { CardId = 6, Duration = 600 },
                [AttackTime(BCardEffect.ModeAttackTimeDecreased, 4)], monster);

            await _ai.TickAsync(monster);
            World.Clock.Advance(Duration.FromMilliseconds(1600));
            await _ai.TickAsync(monster);

            SwingsAtThePlayer(Times.Exactly(2));
        }

        [TestMethod]
        public async Task ACardThatLengthensTheAttackTimeSwingsLater()
        {
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 2);
            await _buffs.ApplyAsync(monster, new CardDto { CardId = 7, Duration = 600 },
                [AttackTime(BCardEffect.ModeAttackTimeIncreased, 4)], monster);

            await _ai.TickAsync(monster);
            World.Clock.Advance(Duration.FromMilliseconds(2000));
            await _ai.TickAsync(monster);

            SwingsAtThePlayer(Times.Once());
        }

        private static BCardDto AttackTime(BCardEffect effect, int steps) => new()
        {
            Type = effect.Type(), SubType = effect.SubType(), FirstData = steps,
        };

        [TestMethod]
        public async Task ARefusedSwingLeavesTheCooldownAlone()
        {
            AcceptSwings(false);
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 2);

            await _ai.TickAsync(monster);
            await _ai.TickAsync(monster);

            SwingsAtThePlayer(Times.Exactly(2));
        }

        [TestMethod]
        public async Task AMonsterThatCannotWalkNeverChases()
        {
            var monster = SpawnMonster(4, 1, m => m.CanWalk = false);
            PlacePlayer(4, 5);
            _aggro.Engage(monster, _session.Character);

            var acted = await _ai.TickAsync(monster);

            Assert.IsTrue(acted);
            Assert.AreEqual((short)1, monster.PositionY);
            SwingsAtThePlayer(Times.Never());
        }

        [TestMethod]
        public async Task ADeadTargetDropsTheAggroAndTheMonsterHeadsHome()
        {
            var monster = SpawnMonster(4, 1);
            monster.PositionY = 6;
            PlacePlayer(4, 6);
            _aggro.Engage(monster, _session.Character);
            _session.Character.Hp = 0;
            _session.Character.IsAlive = false;

            var acted = await _ai.TickAsync(monster);

            Assert.IsTrue(acted);
            Assert.IsFalse(_aggro.Current(monster).HasTarget);
            Assert.AreEqual((short)4, monster.PositionY, "home is 5 cells away and Speed 6 walks 2 cells a second");
            SwingsAtThePlayer(Times.Never());
        }

        [TestMethod]
        [DataRow(true, false, 4)]
        [DataRow(false, false, 6)]
        [DataRow(true, true, 6)]
        public async Task AnNpcThatStandsWalksBackToItsCell(bool canWalk, bool led, int expectedY)
        {
            var npc = _map.SummonNpc(new NpcMonsterDto { NpcMonsterVNum = 2, MaxHp = 100, Level = 5, CanWalk = canWalk, Speed = 6 }, 4, 1);
            npc.PositionY = 6;
            npc.LeaderId = led ? _session.Character.VisualId : 0;

            await _ai.TickAsync(npc);

            Assert.AreEqual((short)expectedY, npc.PositionY);
        }

        [TestMethod]
        public async Task AnNpcThatStandsAlsoTakesTheLastCellHome()
        {
            var npc = _map.SummonNpc(new NpcMonsterDto { NpcMonsterVNum = 2, MaxHp = 100, Level = 5, CanWalk = true, Speed = 6 }, 4, 1);
            npc.PositionY = 2;

            await _ai.TickAsync(npc);

            Assert.AreEqual((short)1, npc.PositionY);
            Assert.IsFalse(await _ai.TickAsync(npc));
        }

        [TestMethod]
        public async Task AMonsterAnEventPlacedStaysWhereItWasMoved()
        {
            var monster = SpawnMonster(4, 1, m => m.IsHostile = false);
            monster.IsMoving = false;
            monster.PositionY = 6;

            await _ai.TickAsync(monster);

            Assert.AreEqual((short)6, monster.PositionY);
        }

        [TestMethod]
        public async Task AMonsterWhoseTargetLeavesTurnsOnTheNextOneWhoHurtIt()
        {
            var monster = SpawnMonster(4, 1, m => m.IsHostile = false);
            PlacePlayer(4, 2);
            var leaver = await World.CreateSessionAsync();
            leaver.Character.MapInstance = _map;
            leaver.Character.PositionX = 5;
            leaver.Character.PositionY = 1;
            RollsAre(99);
            Hurt(monster, leaver.Character, 50);
            Hurt(monster, _session.Character, 25);
            Assert.AreEqual(leaver.Character.VisualId, _aggro.Current(monster).TargetVisualId, "the first one to hurt it keeps its attention");

            World.SessionRegistry.Unregister(leaver.ConnectedChannel.Id);

            Assert.IsTrue(await _ai.TickAsync(monster));
            SwingsAtThePlayer(Times.Once());
            Assert.AreEqual(_session.Character.VisualId, _aggro.Current(monster).TargetVisualId);
        }

        [TestMethod]
        [DataRow((short)2, MapInstanceType.TimeSpaceInstance, 14, true)]
        [DataRow((short)2, MapInstanceType.TimeSpaceInstance, 15, false)]
        [DataRow((short)3, MapInstanceType.TimeSpaceInstance, 24, true)]
        [DataRow((short)3, MapInstanceType.TimeSpaceInstance, 25, false)]
        [DataRow((short)2, MapInstanceType.RaidInstance, 32, true)]
        [DataRow((short)2, MapInstanceType.RaidInstance, 33, false)]
        [DataRow((short)3, MapInstanceType.RaidInstance, 66, true)]
        [DataRow((short)3, MapInstanceType.RaidInstance, 67, false)]
        public async Task AMonsterStruckBySomebodyElseTurnsOnThemNowAndThen(short away, MapInstanceType place, int roll, bool turns)
        {
            var monster = SpawnMonster(4, 1);
            PlacePlayer((short)(4 + away), 1);
            var other = await World.CreateSessionAsync();
            _map.MapInstanceType = place;
            _aggro.Engage(monster, _session.Character);
            RollsAre(roll);

            Hurt(monster, other.Character, 1);

            Assert.AreEqual(turns ? other.Character.VisualId : _session.Character.VisualId, _aggro.Current(monster).TargetVisualId);
        }

        [TestMethod]
        [DataRow((short)6, (short)2, MapInstanceType.BaseMapInstance, 39, true)]
        [DataRow((short)6, (short)2, MapInstanceType.BaseMapInstance, 40, false)]
        [DataRow((short)6, (short)3, MapInstanceType.BaseMapInstance, 25, false)]
        [DataRow((short)5, (short)2, MapInstanceType.BaseMapInstance, 25, false)]
        [DataRow((short)6, (short)2, MapInstanceType.RaidInstance, 89, true)]
        [DataRow((short)6, (short)2, MapInstanceType.RaidInstance, 90, false)]
        public async Task AMonsterWhoseTargetIsFarOffTurnsMoreOftenOnWhoeverStrikesItFromBeside(short targetAway, short otherAway,
            MapInstanceType place, int roll, bool turns)
        {
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, (short)(1 + targetAway));
            var other = await World.CreateSessionAsync();
            other.Character.PositionX = (short)(4 + otherAway);
            other.Character.PositionY = 1;
            _map.MapInstanceType = place;
            _aggro.Engage(monster, _session.Character);
            RollsAre(roll);

            Hurt(monster, other.Character, 1);

            Assert.AreEqual(turns ? other.Character.VisualId : _session.Character.VisualId, _aggro.Current(monster).TargetVisualId);
        }

        [TestMethod]
        public async Task HoweverHardAndOftenItIsStruckAMonsterWeighsItOncePerBlowOfItsOwn()
        {
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 2);
            var other = await World.CreateSessionAsync();
            _aggro.Engage(monster, _session.Character);
            RollsAre(99);
            Hurt(monster, other.Character, 1);
            RollsAre(0);

            Hurt(monster, other.Character, 30000);
            var beforeItsBlow = _aggro.Current(monster).TargetVisualId;
            _aggro.KeepFighting(monster, _session.Character.VisualType, _session.Character.VisualId);
            Hurt(monster, other.Character, 1);

            Assert.AreEqual((_session.Character.VisualId, other.Character.VisualId),
                (beforeItsBlow, _aggro.Current(monster).TargetVisualId));
        }

        [TestMethod]
        public async Task AMonsterWhoseTargetLeavesForgetsSomeoneWhoHasNotHurtIt()
        {
            var monster = SpawnMonster(4, 1, m => m.IsHostile = false);
            PlacePlayer(4, 2);
            var leaver = await World.CreateSessionAsync();
            leaver.Character.MapInstance = _map;
            Hurt(monster, leaver.Character, 50);

            World.SessionRegistry.Unregister(leaver.ConnectedChannel.Id);

            Assert.IsFalse(await _ai.TickAsync(monster));
            SwingsAtThePlayer(Times.Never());
            Assert.IsFalse(_aggro.Current(monster).HasTarget);
        }

        [TestMethod]
        public async Task TheChasePathIsKeptOnTheMonsterAndDroppedWithItsTarget()
        {
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 6);
            await _ai.TickAsync(monster);

            Assert.AreEqual((short)6, monster.ChasePath?.TargetY);

            _session.Character.Hp = 0;
            _session.Character.IsAlive = false;
            monster.PositionX = monster.FirstX;
            monster.PositionY = monster.FirstY;
            await _ai.TickAsync(monster);

            Assert.IsNull(monster.ChasePath);
        }

        [TestMethod]
        public async Task AMonsterMovedOffItsCachedPathPlansAgain()
        {
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 6);
            await _ai.TickAsync(monster);
            monster.PositionY = 1;
            World.Clock.Advance(Duration.FromSeconds(1));

            await _ai.TickAsync(monster);

            Assert.AreEqual((short)4, monster.PositionY, "walks 3 cells from where it stands, not on from the old path");
        }

        [TestMethod]
        public async Task AMonsterWithNoWayToItsTargetPausesBeforeSearchingAgain()
        {
            var searches = 0;
            var pathfinder = new Mock<IPathfinder>();
            pathfinder.Setup(p => p.FindPath(It.IsAny<(short, short)>(), It.IsAny<(short, short)>()))
                .Returns(() =>
                {
                    searches++;
                    return new List<(short, short)>();
                });
            var pathfinding = new Mock<IPathfindingService>();
            pathfinding.Setup(p => p.ForMap(It.IsAny<GameObject.Map.Map>())).Returns(pathfinder.Object);
            var ai = Ai(random: new Mock<IRandomProvider>().Object, pathfinding: pathfinding.Object);
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 5);

            for (var tick = 0; tick < 5; tick++)
            {
                await ai.TickAsync(monster);
            }

            Assert.AreEqual(1, searches);

            World.Clock.Advance(Duration.FromSeconds(3));
            await ai.TickAsync(monster);

            Assert.AreEqual(2, searches);
        }

        [TestMethod]
        public async Task AMonsterAwayFromHomeWalksBackAtItsWalkingSpeed()
        {
            var monster = SpawnMonster(4, 1, m => m.IsHostile = false);
            monster.PositionY = 6;

            var acted = await _ai.TickAsync(monster);

            Assert.IsTrue(acted);
            Assert.AreEqual((short)4, monster.PositionY, "Speed 6 walks 2 cells a second");
            var move = _map.LastPackets.OfType<MovePacket>().LastOrDefault();
            Assert.AreEqual((byte)6, move?.Speed);
        }

        [TestMethod]
        public async Task AChaserRunsAtHalfAgainItsSpeedAndShowsIt()
        {
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 7);
            _aggro.Engage(monster, _session.Character);

            await _ai.TickAsync(monster);
            Assert.AreEqual((short)4, monster.PositionY, "chase speed 9 covers 3 cells a second");
            Assert.AreEqual((byte)9, _map.LastPackets.OfType<MovePacket>().LastOrDefault()?.Speed);

            World.Clock.Advance(Duration.FromMilliseconds(400));
            await _ai.TickAsync(monster);

            Assert.AreEqual((short)5, monster.PositionY, "a third of a second per cell");
        }

        [TestMethod]
        public async Task AChaserDoesNotStepAgainBeforeItsPaceAllows()
        {
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 7);
            _aggro.Engage(monster, _session.Character);
            await _ai.TickAsync(monster);

            World.Clock.Advance(Duration.FromMilliseconds(200));
            Assert.IsTrue(await _ai.TickAsync(monster), "still chasing while it waits for its next step");

            Assert.AreEqual((short)4, monster.PositionY);
        }

        [TestMethod]
        public async Task AMonsterSlowedBelowACellASecondStillChases()
        {
            var monster = SpawnMonster(4, 1);
            monster.Speed = 1;
            PlacePlayer(4, 7);
            _aggro.Engage(monster, _session.Character);
            await _ai.TickAsync(monster);
            Assert.AreEqual((short)2, monster.PositionY);

            World.Clock.Advance(Duration.FromSeconds(2));
            await _ai.TickAsync(monster);
            Assert.AreEqual((short)2, monster.PositionY, "speed 1 takes three seconds for a cell");

            World.Clock.Advance(Duration.FromSeconds(1));
            await _ai.TickAsync(monster);
            Assert.AreEqual((short)3, monster.PositionY);
        }

        [TestMethod]
        public async Task AMonsterWithinTheWanderLimitLeavesTheWanderingToTheCaller()
        {
            var monster = SpawnMonster(4, 1, m => m.IsHostile = false);
            monster.PositionY = 5;

            Assert.IsFalse(await _ai.TickAsync(monster));
            Assert.AreEqual((short)5, monster.PositionY);
        }

        [TestMethod]
        public async Task AMonsterOfATimeSpaceNeverHeadsBackHome()
        {
            var monster = SpawnMonster(4, 1, m => m.IsHostile = false);
            monster.MapInstance.MapInstanceType = MapInstanceType.TimeSpaceInstance;
            monster.PositionY = 7;

            Assert.IsFalse(await _ai.TickAsync(monster));
            Assert.AreEqual((short)7, monster.PositionY);
        }

        [TestMethod]
        public async Task AMonsterAtHomeWithNothingToDoLeavesTheWanderingToTheCaller()
        {
            var monster = SpawnMonster(4, 1, m => m.IsHostile = false);

            Assert.IsFalse(await _ai.TickAsync(monster));
        }

        [TestMethod]
        public async Task ADeadMonsterDoesNothing()
        {
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 2);
            monster.Hp = 0;
            monster.IsAlive = false;

            Assert.IsFalse(await _ai.TickAsync(monster));
            SwingsAtThePlayer(Times.Never());
        }

        [TestMethod]
        public async Task AGroupMemberJoinsTheFightOfAnotherMemberOfItsRace()
        {
            var (fighting, idle) = SpawnGroup(GroupAttackType.SameRace, m => m.Race = 2, m => m.Race = 2);
            PlacePlayer(4, 4);
            _aggro.Engage(fighting, _session.Character);

            Assert.IsTrue(await _ai.TickAsync(idle));
            SwingsAtThePlayerFrom(idle, Times.Once());
        }

        [TestMethod]
        public async Task AGroupMemberDoesNotJoinAgainstABearerUnseenBeyondFiveSpaces()
        {
            var (fighting, idle) = SpawnGroup(GroupAttackType.SameRace, m => m.Race = 2, m => { m.Race = 2; m.NoticeRange = 10; });
            PlacePlayer(10, 5);
            await HoldAsync(BCardEffect.QuestInvisibleBeyondFiveSpaces);
            _aggro.Engage(fighting, _session.Character);

            Assert.IsFalse(await _ai.TickAsync(idle));
            SwingsAtThePlayerFrom(idle, Times.Never());
        }

        [TestMethod]
        public async Task AMonsterOfAnotherRaceStaysOutOfTheFight()
        {
            var (fighting, idle) = SpawnGroup(GroupAttackType.SameRace, m => m.Race = 2, m => m.Race = 3);
            PlacePlayer(4, 4);
            _aggro.Engage(fighting, _session.Character);

            Assert.IsFalse(await _ai.TickAsync(idle));
            SwingsAtThePlayerFrom(idle, Times.Never());
        }

        [TestMethod]
        public async Task AGroupMemberJoinsTheFightOfAnotherMemberWithItsIcon()
        {
            var (fighting, idle) = SpawnGroup(GroupAttackType.SameIcon, m => m.IconId = 7, m => m.IconId = 7);
            PlacePlayer(4, 4);
            _aggro.Engage(fighting, _session.Character);

            Assert.IsTrue(await _ai.TickAsync(idle));
            SwingsAtThePlayerFrom(idle, Times.Once());
        }

        [TestMethod]
        public async Task AGroupMemberIgnoresAFightBeyondItsNoticeRange()
        {
            var (fighting, idle) = SpawnGroup(GroupAttackType.SameRace, m => m.Race = 2, m =>
            {
                m.Race = 2;
                m.NoticeRange = 1;
            });
            PlacePlayer(4, 2);
            _aggro.Engage(fighting, _session.Character);

            Assert.IsFalse(await _ai.TickAsync(idle));
            SwingsAtThePlayerFrom(idle, Times.Never());
        }

        [TestMethod]
        [DataRow((byte)2, false, false, 1)]
        [DataRow((byte)0, false, false, 0)]
        [DataRow((byte)0, true, false, 1)]
        [DataRow((byte)0, true, true, 0)]
        public async Task ASkillBuffingTheMonstersAroundItIsCastAtAnyDistance(byte hitType, bool handsOutACard, bool alsoHasAnotherCard, int casts)
        {
            var catalog = EmptyCatalog();
            catalog.Setup(c => c.GetSkills(1)).Returns(new List<NpcMonsterSkillDto> { new() { NpcMonsterVNum = 1, SkillVNum = 567, Rate = 100 } });
            var cards = new List<BCardDto>();
            if (handsOutACard)
            {
                cards.Add(new BCardDto { Type = BCardEffect.BuffChanceCausing.Type(), SubType = BCardEffect.BuffChanceCausing.SubType() });
            }

            if (alsoHasAnotherCard)
            {
                cards.Add(new BCardDto { Type = BCardType.CardType.FearSkill, SubType = 11 });
            }

            catalog.Setup(c => c.GetSkillBCards(567)).Returns(cards);
            catalog.Setup(c => c.GetNpcBCards(It.IsAny<short>())).Returns(new List<BCardDto>());
            var random = new Mock<IRandomProvider>();
            var ai = Ai(catalog: catalog.Object, random: random.Object, skills: new SkillCatalog([new SkillDto { SkillVNum = 567, Range = 1, TargetType = 1, HitType = hitType, TargetRange = 10 }]));
            var monster = SpawnMonster(4, 1, m => m.CanWalk = false);
            PlacePlayer(4, 5);
            _aggro.Engage(monster, _session.Character);

            await ai.TickAsync(monster);

            _battle.Verify(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(),
                It.Is<HitArguments>(a => a.Skill != null && a.Skill.SkillVNum == 567)), Times.Exactly(casts));
        }

        [TestMethod]
        [DataRow(SkillKind.Support, (byte)0, 1)]
        [DataRow(SkillKind.Support, (byte)1, 0)]
        [DataRow(SkillKind.Attack, (byte)0, 0)]
        public async Task ASupportSkillWithoutARangeIsCastWhereverTheTargetIs(SkillKind kind, byte range, int casts)
        {
            var ai = AiWithSkill(new SkillDto { SkillVNum = 474, Range = range, TargetType = 0, Kind = kind, Cooldown = 150 });
            BlockSight(4, 3);
            var monster = SpawnMonster(4, 1, m => m.CanWalk = false);
            PlacePlayer(4, 5);
            _aggro.Engage(monster, _session.Character);

            await ai.TickAsync(monster);

            CastsSkill(474, Times.Exactly(casts));
        }

        [TestMethod]
        [DataRow((byte)0, (byte)7, 1)]
        [DataRow((byte)0, (byte)1, 0)]
        [DataRow((byte)50, (byte)1, 1)]
        [DataRow((byte)25, (byte)0, 1)]
        public async Task ASkillStrikingAroundTheMonsterReachesAsFarAsItsAreaOrItsRange(byte range, byte area, int casts)
        {
            var ai = AiWithSkill(new SkillDto { SkillVNum = 491, Range = range, TargetType = 1, HitType = 1, TargetRange = area, Cooldown = 50 });
            BlockSight(4, 2);
            var monster = SpawnMonster(4, 1, m => m.CanWalk = false);
            PlacePlayer(4, 3);
            _aggro.Engage(monster, _session.Character);

            await ai.TickAsync(monster);

            CastsSkill(491, Times.Exactly(casts));
        }

        [TestMethod]
        [DataRow((short)100, (byte)0, 30, (short)3, 0, DisplayName = "In reach of the blow")]
        [DataRow((short)100, (byte)0, 30, (short)7, 1, DisplayName = "Out of reach of the blow")]
        [DataRow((short)70, (byte)0, 30, (short)3, 0, DisplayName = "In reach, usually cast")]
        [DataRow((short)60, (byte)0, 30, (short)3, 1, DisplayName = "In reach, often cast")]
        [DataRow((short)25, (byte)0, 30, (short)3, 1, DisplayName = "In reach, seldom cast")]
        [DataRow((short)100, (byte)1, 30, (short)3, 1, DisplayName = "In reach, area skill")]
        [DataRow((short)100, (byte)0, 0, (short)3, 1, DisplayName = "In reach, no cooldown")]
        public async Task AMonsterKeepsItsUsualLongRangeSkillForATargetBeyondItsBlow(short rate, byte hitType, int cooldown, short playerY, int casts)
        {
            var skill = new SkillDto { SkillVNum = 607, CastId = 2, Range = 6, HitType = hitType, Cooldown = (short)cooldown };
            var ai = AiWithSkills([skill], [new() { NpcMonsterVNum = 1, SkillVNum = 607, Rate = rate }]);
            var monster = SpawnMonster(4, 1, m =>
            {
                m.CanWalk = false;
                m.BasicRange = 3;
            });
            PlacePlayer(4, playerY);
            _aggro.Engage(monster, _session.Character);

            await ai.TickAsync(monster);

            CastsSkill(607, Times.Exactly(casts));
        }

        [TestMethod]
        [DataRow((byte)5, 4, new int[0], 2000)]
        [DataRow((byte)0, 4, new int[0], 2000)]
        [DataRow((byte)4, 2, new int[0], 2000)]
        [DataRow((byte)4, 3, new[] { 7 }, 3000)]
        [DataRow((byte)2, 1, new[] { 5 }, 3000)]
        [DataRow((byte)2, 1, new[] { 6, 9, 0 }, 5000)]
        public async Task AMonsterOfLowerReadinessPausesBeforeItsNextBlow(byte readiness, int firstRoll, int[] laterRolls, int milliseconds)
        {
            _random.Setup(r => r.Next(0, 5)).Returns(firstRoll);
            var later = new Queue<int>(laterRolls);
            _random.Setup(r => r.Next(0, 10)).Returns(() => later.TryDequeue(out var roll) ? roll : 0);
            var monster = SpawnMonster(4, 1, m =>
            {
                m.BasicCooldown = 10;
                m.BasicHitChance = readiness;
            });
            PlacePlayer(4, 2);

            await _ai.TickAsync(monster);
            World.Clock.Advance(Duration.FromMilliseconds(milliseconds));
            await _ai.TickAsync(monster);
            SwingsAtThePlayer(Times.Once());

            World.Clock.Advance(Duration.FromMilliseconds(400));
            await _ai.TickAsync(monster);
            SwingsAtThePlayer(Times.Exactly(2));
        }

        [TestMethod]
        [DataRow((byte)0, false, MonsterRaceType.Plant, 0)]
        [DataRow((byte)0, false, MonsterRaceType.Monster, 1)]
        [DataRow((byte)0, true, MonsterRaceType.Plant, 1)]
        [DataRow((byte)3, false, MonsterRaceType.Plant, 1)]
        public async Task ARootedPlantOfNoReadinessNeverStrikesBack(byte readiness, bool canWalk, MonsterRaceType kind, int swings)
        {
            var monster = SpawnMonster(4, 1, m =>
            {
                m.BasicHitChance = readiness;
                m.CanWalk = canWalk;
                m.RaceType = (byte)kind;
            });
            PlacePlayer(4, 2);
            _aggro.Engage(monster, _session.Character);

            await _ai.TickAsync(monster);

            SwingsAtThePlayer(Times.Exactly(swings));
        }

        [TestMethod]
        public async Task ARootedPlantOfNoReadinessStillCastsItsSkills()
        {
            var ai = AiWithSkill(new SkillDto { SkillVNum = 425, CastId = 2, Range = 5, Cooldown = 100 });
            var monster = SpawnMonster(4, 1, m =>
            {
                m.BasicHitChance = 0;
                m.CanWalk = false;
            });
            PlacePlayer(4, 2);

            await ai.TickAsync(monster);

            CastsSkill(425, Times.Once());
        }

        [TestMethod]
        public async Task ARootedPlantOfNoReadinessRollsItsSkillsOncePerTurn()
        {
            var random = new Mock<IRandomProvider>();
            var ai = AiWithSkills([new SkillDto { SkillVNum = 425, CastId = 2, Range = 5, Cooldown = 100 }],
                [new() { NpcMonsterVNum = 1, SkillVNum = 425, Rate = 20 }], chanceRoll: 99, random: random);
            var monster = SpawnMonster(4, 1, m =>
            {
                m.BasicHitChance = 0;
                m.CanWalk = false;
            });
            PlacePlayer(4, 2);

            await ai.TickAsync(monster);
            await ai.TickAsync(monster);
            random.Verify(r => r.Next(0, 100), Times.Once());

            World.Clock.Advance(Duration.FromMilliseconds(2400));
            await ai.TickAsync(monster);
            random.Verify(r => r.Next(0, 100), Times.Exactly(2));
        }

        [TestMethod]
        public async Task AMonsterCastingASkillSpendsItsMana()
        {
            var ai = AiWithSkill(new SkillDto { SkillVNum = 425, CastId = 2, Range = 5, Cooldown = 100, MpCost = 30 });
            var monster = SpawnMonster(4, 1, m => m.BasicRange = 5);
            PlacePlayer(4, 2);

            await ai.TickAsync(monster);

            CastsSkill(425, Times.Once());
            Assert.AreEqual(20, monster.Mp);
        }

        [TestMethod]
        public async Task AMonsterShortOfManaForItsSkillUsesItsBasicAttack()
        {
            var ai = AiWithSkill(new SkillDto { SkillVNum = 425, CastId = 2, Range = 5, Cooldown = 100, MpCost = 30 });
            var monster = SpawnMonster(4, 1);
            monster.Mp = 29;
            PlacePlayer(4, 2);

            await ai.TickAsync(monster);

            CastsSkill(425, Times.Never());
            SwingsAtThePlayer(Times.Once());
            Assert.AreEqual(29, monster.Mp);
        }

        [TestMethod]
        public async Task AMonsterWhoseSkillIsRefusedKeepsItsMana()
        {
            var ai = AiWithSkill(new SkillDto { SkillVNum = 425, CastId = 2, Range = 5, Cooldown = 100, MpCost = 30 });
            AcceptSwings(false);
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 2);

            await ai.TickAsync(monster);

            Assert.AreEqual(50, monster.Mp);
        }

        [TestMethod]
        [DataRow((short)0, 0, 0)]
        [DataRow((short)30, 29, 1)]
        [DataRow((short)30, 30, 0)]
        [DataRow((short)100, 99, 1)]
        public async Task AMonsterCastsASkillOnItsOwnCastChance(short rate, int roll, int casts)
        {
            var skill = new SkillDto { SkillVNum = 425, CastId = 2, Range = 5, Cooldown = 100 };
            var ai = AiWithSkills([skill], [new() { NpcMonsterVNum = 1, SkillVNum = 425, Rate = rate }], roll);
            var monster = SpawnMonster(4, 1, m => m.BasicRange = 5);
            PlacePlayer(4, 2);

            await ai.TickAsync(monster);

            CastsSkill(425, Times.Exactly(casts));
            SwingsAtThePlayer(Times.Exactly(1 - casts));
        }

        [TestMethod]
        public async Task AMonsterAttacksWithItsBasicAttackSkillAtItsBasicPace()
        {
            var skill = new SkillDto { SkillVNum = 503, CastId = 0, Range = 3, Cooldown = 10 };
            var ai = AiWithSkills([skill], [new() { NpcMonsterVNum = 1, SkillVNum = 503, IsBasicAttack = true }]);
            var monster = SpawnMonster(4, 1, m => m.BasicCooldown = 10);
            PlacePlayer(4, 3);

            await ai.TickAsync(monster);
            World.Clock.Advance(Duration.FromMilliseconds(1900));
            await ai.TickAsync(monster);

            CastsSkill(503, Times.Once());
            World.Clock.Advance(Duration.FromMilliseconds(200));
            await ai.TickAsync(monster);
            CastsSkill(503, Times.Exactly(2));
        }

        [TestMethod]
        public async Task AMonsterThatCastASkillWaitsOutItsBasicCooldownBeforeAttackingAgain()
        {
            var skill = new SkillDto { SkillVNum = 425, CastId = 2, Range = 5, Cooldown = 100 };
            var ai = AiWithSkills([skill], [new() { NpcMonsterVNum = 1, SkillVNum = 425, Rate = 100 }]);
            var monster = SpawnMonster(4, 1, m => { m.BasicCooldown = 10; m.BasicRange = 5; });
            PlacePlayer(4, 2);

            await ai.TickAsync(monster);
            World.Clock.Advance(Duration.FromMilliseconds(400));
            await ai.TickAsync(monster);

            CastsSkill(425, Times.Once());
            SwingsAtThePlayer(Times.Never());
        }

        [TestMethod]
        public async Task AMonsterSkillCooldownCountsFifthsOfASecond()
        {
            var skill = new SkillDto { SkillVNum = 425, CastId = 2, Range = 5, Cooldown = 10 };
            var ai = AiWithSkills([skill], [new() { NpcMonsterVNum = 1, SkillVNum = 425, Rate = 100 }]);
            var monster = SpawnMonster(4, 1, m => { m.BasicCooldown = 1; m.BasicRange = 5; });
            PlacePlayer(4, 2);

            await ai.TickAsync(monster);
            World.Clock.Advance(Duration.FromMilliseconds(1900));
            await ai.TickAsync(monster);

            CastsSkill(425, Times.Once());
            World.Clock.Advance(Duration.FromMilliseconds(800));
            await ai.TickAsync(monster);
            CastsSkill(425, Times.Exactly(2));
        }

        [TestMethod]
        public async Task ACardThatLengthensCooldownsSlowsAMonstersSkills()
        {
            var skill = new SkillDto { SkillVNum = 425, CastId = 2, Range = 5, Cooldown = 10 };
            var ai = AiWithSkills([skill], [new() { NpcMonsterVNum = 1, SkillVNum = 425, Rate = 100 }]);
            var monster = SpawnMonster(4, 1, m => { m.BasicCooldown = 1; m.BasicRange = 5; });
            PlacePlayer(4, 2);
            await _buffs.ApplyAsync(monster, new CardDto { CardId = 589, Duration = 600 }, [new BCardDto
            {
                CardId = 589, Type = BCardEffect.MoraleSkillCooldownIncreased.Type(),
                SubType = BCardEffect.MoraleSkillCooldownIncreased.SubType(), FirstData = 50,
            }], _session.Character);

            await ai.TickAsync(monster);
            World.Clock.Advance(Duration.FromMilliseconds(2800));
            await ai.TickAsync(monster);
            CastsSkill(425, Times.Once());

            World.Clock.Advance(Duration.FromMilliseconds(800));
            await ai.TickAsync(monster);
            CastsSkill(425, Times.Exactly(2));
        }

        [TestMethod]
        public async Task ACardThatShortensTheRangeOfAttacksMakesAMonsterComeCloser()
        {
            var monster = SpawnMonster(4, 1, m => m.BasicRange = 5);
            PlacePlayer(4, 5);
            await _buffs.ApplyAsync(monster, new CardDto { CardId = 1489, Duration = 600 }, [new BCardDto
            {
                CardId = 1489, Type = BCardEffect.FearSkillAttackRangedDecreased.Type(),
                SubType = BCardEffect.FearSkillAttackRangedDecreased.SubType(), FirstData = 2,
            }], _session.Character);

            await _ai.TickAsync(monster);
            SwingsAtThePlayer(Times.Never());
            Assert.AreNotEqual((short)1, monster.PositionY);

            await _buffs.ClearAsync(monster);
            World.Clock.Advance(Duration.FromSeconds(5));
            await _ai.TickAsync(monster);
            SwingsAtThePlayer(Times.Once());
        }

        [TestMethod]
        public async Task ABasicAttackSkillReachesAsFarAsTheMonstersBasicRange()
        {
            var skill = new SkillDto { SkillVNum = 1231, CastId = 0, Range = 1, Cooldown = 30 };
            var ai = AiWithSkills([skill], [new() { NpcMonsterVNum = 1, SkillVNum = 1231, IsBasicAttack = true }]);
            var monster = SpawnMonster(4, 1, m => m.BasicRange = 20);
            PlacePlayer(4, 5);

            await ai.TickAsync(monster);

            CastsSkill(1231, Times.Once());
            Assert.AreEqual((short)1, monster.PositionY);
        }

        [TestMethod]
        public async Task AMonsterCooldownsRunFromTheBlowOfASkillWithACastTime()
        {
            var skill = new SkillDto { SkillVNum = 503, CastId = 0, Range = 3, Cooldown = 10, CastTime = 6 };
            var ai = AiWithSkills([skill], [new() { NpcMonsterVNum = 1, SkillVNum = 503, IsBasicAttack = true }]);
            var monster = SpawnMonster(4, 1, m => m.BasicCooldown = 10);
            PlacePlayer(4, 3);

            await ai.TickAsync(monster);
            await Eventually.TrueAsync(() => monster.CastingUntil == Instant.MinValue);
            World.Clock.Advance(Duration.FromMilliseconds(2900));
            await ai.TickAsync(monster);

            CastsSkill(503, Times.Once());
            World.Clock.Advance(Duration.FromMilliseconds(200));
            await ai.TickAsync(monster);
            await Eventually.TrueAsync(() => monster.CastingUntil == Instant.MinValue);
            CastsSkill(503, Times.Exactly(2));
        }

        [TestMethod]
        public async Task APlainBlowWithACastTimeCoolsDownFromTheBlow()
        {
            var ai = AiWithSkills([], []);
            var monster = SpawnMonster(4, 1, m =>
            {
                m.BasicCooldown = 10;
                m.BasicArea = 6;
            });
            PlacePlayer(4, 2);

            await ai.TickAsync(monster);
            await Eventually.TrueAsync(() => monster.CastingUntil == Instant.MinValue);
            World.Clock.Advance(Duration.FromMilliseconds(2900));
            await ai.TickAsync(monster);

            SwingsAtThePlayer(Times.Once());
            World.Clock.Advance(Duration.FromMilliseconds(200));
            await ai.TickAsync(monster);
            await Eventually.TrueAsync(() => monster.CastingUntil == Instant.MinValue);
            SwingsAtThePlayer(Times.Exactly(2));
        }

        [TestMethod]
        public async Task ABlowIsNotStruckAtSomeoneWhoLeftBeforeItsWindUpBegan()
        {
            var ai = AiWithSkills([], []);
            var monster = SpawnMonster(4, 1, m => m.BasicArea = 6);
            PlacePlayer(4, 2);

            await _map.Executor.RunAsync(async () =>
            {
                await ai.TickAsync(monster);
                _map.EcsWorld.DestroyEntity(_session.Character.Entity);
            });

            await Eventually.TrueAsync(() => monster.CastingUntil == Instant.MinValue);
            _battle.Verify(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()), Times.Never);
        }

        [TestMethod]
        public async Task AMonsterNeverCastsAHeldSkillOfItsOwnAccord()
        {
            var ai = AiWithSkill(new SkillDto { SkillVNum = 1224, CastId = 2, Range = 5, Cooldown = 10 });
            var monster = SpawnMonster(4, 1);
            monster.HeldSkills = [1224];
            PlacePlayer(4, 2);

            await ai.TickAsync(monster);

            CastsSkill(1224, Times.Never());
            SwingsAtThePlayer(Times.Once());
        }

        [TestMethod]
        public async Task AMonsterCastsAnOrderedSkillOnceOnItsNextMoveWhateverItsChance()
        {
            var skill = new SkillDto { SkillVNum = 1226, CastId = 2, Range = 1, TargetType = 1, Cooldown = 20 };
            var ai = AiWithSkills([skill], [new() { NpcMonsterVNum = 1, SkillVNum = 1226, Rate = 0 }]);
            var monster = SpawnMonster(4, 1, m => m.BasicRange = 6);
            monster.HeldSkills = [1226];
            monster.OrderedSkill = 1226;
            PlacePlayer(4, 5);

            await ai.TickAsync(monster);
            World.Clock.Advance(Duration.FromSeconds(10));
            await ai.TickAsync(monster);

            CastsSkill(1226, Times.Once());
            Assert.IsNull(monster.OrderedSkill);
        }

        [TestMethod]
        public async Task AnOrderedSkillWaitsForTheMonstersNextMove()
        {
            var skill = new SkillDto { SkillVNum = 1226, CastId = 2, Range = 1, TargetType = 1, Cooldown = 20 };
            var ai = AiWithSkills([skill], [new() { NpcMonsterVNum = 1, SkillVNum = 1226, Rate = 0 }]);
            var monster = SpawnMonster(4, 1, m => m.BasicCooldown = 10);
            PlacePlayer(4, 2);

            await ai.TickAsync(monster);
            monster.OrderedSkill = 1226;
            World.Clock.Advance(Duration.FromMilliseconds(1900));
            await ai.TickAsync(monster);
            CastsSkill(1226, Times.Never());

            World.Clock.Advance(Duration.FromMilliseconds(200));
            await ai.TickAsync(monster);
            CastsSkill(1226, Times.Once());
        }

        private MonsterAi AiWithSkill(SkillDto skill) =>
            AiWithSkills([skill], [new() { NpcMonsterVNum = 1, SkillVNum = skill.SkillVNum, Rate = 100 }]);

        private MonsterAi AiWithSkills(List<SkillDto> skills, List<NpcMonsterSkillDto> monsterSkills, int chanceRoll = 0,
            Mock<IRandomProvider>? random = null)
        {
            var catalog = EmptyCatalog();
            catalog.Setup(c => c.GetSkills(1)).Returns(monsterSkills);
            catalog.Setup(c => c.GetSkillBCards(It.IsAny<short>())).Returns(new List<BCardDto>());
            catalog.Setup(c => c.GetNpcBCards(It.IsAny<short>())).Returns(new List<BCardDto>());
            random ??= new Mock<IRandomProvider>();
            random.Setup(r => r.Next(0, 100)).Returns(chanceRoll);
            return Ai(catalog: catalog.Object, random: random.Object, skills: new SkillCatalog(skills));
        }

        private void CastsSkill(short skillVnum, Times times) =>
            _battle.Verify(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(),
                It.Is<HitArguments>(a => a.Skill != null && a.Skill.SkillVNum == skillVnum)), times);

        [TestMethod]
        public async Task ADelayedCastRunsAsWorkOfTheMapOnceTheTickThatStartedItIsOver()
        {
            var catalog = EmptyCatalog();
            catalog.Setup(c => c.GetSkills(1)).Returns(new List<NpcMonsterSkillDto>
            {
                new() { NpcMonsterVNum = 1, SkillVNum = 50, Rate = 100 }
            });
            var ai = Ai(catalog: catalog.Object, random: new Mock<IRandomProvider>().Object,
                skills: new SkillCatalog([new SkillDto { SkillVNum = 50, CastId = 3, Range = 2, Cooldown = 100, CastTime = 10 }]));
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 3);
            var map = monster.MapInstance.NotNull();
            var tickOver = false;
            var hit = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _battle.Setup(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.Is<HitArguments>(a => a.SkillId == 3)))
                .Returns(() =>
                {
                    hit.TrySetResult(tickOver && map.Executor.IsCurrent && MapExecutor.CanStepAway);
                    return Task.FromResult(true);
                });

            await map.Executor.RunAsync(async () =>
            {
                await ai.TickAsync(monster);
                await Task.Delay(100);
                tickOver = true;
            });

            Assert.IsTrue(await hit.Task.WaitAsync(TimeSpan.FromSeconds(5)), "the hit waits for the tick, holds the map and can give it back");
        }

        [TestMethod]
        public async Task ADelayedCastWaitsForTheCastersMap()
        {
            var catalog = EmptyCatalog();
            catalog.Setup(c => c.GetSkills(1)).Returns(new List<NpcMonsterSkillDto>
            {
                new() { NpcMonsterVNum = 1, SkillVNum = 50, Rate = 100 }
            });
            var ai = Ai(catalog: catalog.Object, random: new Mock<IRandomProvider>().Object,
                skills: new SkillCatalog([new SkillDto { SkillVNum = 50, CastId = 3, Range = 2, Cooldown = 100, CastTime = 10 }]));
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 3);
            var map = monster.MapInstance.NotNull();
            var mapHeld = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseMap = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var holding = map.Executor.RunAsync(async () =>
            {
                mapHeld.TrySetResult();
                await releaseMap.Task;
            });
            await mapHeld.Task;

            try
            {
                Assert.IsTrue(await ai.TickAsync(monster));
                await Task.Delay(100);
                CastsSkill(50, Times.Never());
                Assert.AreNotEqual(Instant.MinValue, monster.CastingUntil, "the wind-up waits for the caster's map");
            }
            finally
            {
                releaseMap.TrySetResult();
                await holding;
            }

            await Eventually.TrueAsync(() => monster.CastingUntil == Instant.MinValue);
            CastsSkill(50, Times.Once());
        }

        // The shared fixture map declares 8 rows but ships 6, which the pathfinder walks off.
        [TestMethod]
        public async Task AMonsterWindingUpASkillStandsStillUntilItsHitResolvesWithoutHoldingUpTheLoop()
        {
            var catalog = EmptyCatalog();
            catalog.Setup(c => c.GetSkills(1)).Returns(new List<NpcMonsterSkillDto>
            {
                new() { NpcMonsterVNum = 1, SkillVNum = 50, Rate = 100 }
            });
            var random = new Mock<IRandomProvider>();
            var ai = Ai(catalog: catalog.Object, random: random.Object, skills: new SkillCatalog([new SkillDto { SkillVNum = 50, CastId = 3, Range = 2, Cooldown = 100, CastTime = 10 }]));
            var cast = new TaskCompletionSource<bool>();
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _battle.Setup(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.Is<HitArguments>(a => a.SkillId == 3)))
                .Returns(() =>
                {
                    started.TrySetResult();
                    return cast.Task;
                });
            var monster = SpawnMonster(4, 1);
            PlacePlayer(4, 3);

            Assert.IsTrue(await ai.TickAsync(monster));
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            PlacePlayer(4, 6);
            await ai.TickAsync(monster);

            Assert.AreEqual((short)1, monster.PositionY);
            _battle.Verify(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()), Times.Once);

            World.Clock.Advance(Duration.FromMilliseconds(1000));
            await ai.TickAsync(monster);
            Assert.AreEqual((short)1, monster.PositionY, "the hit has not resolved yet");

            cast.SetResult(true);
            // The hit resolves on its own task, which frees the monster once it has finished.
            await Eventually.TrueAsync(() => monster.CastingUntil == Instant.MinValue);
            await ai.TickAsync(monster);
            Assert.AreNotEqual((short)1, monster.PositionY);
        }

        [TestMethod]
        public async Task AMonsterRunningAwayStepsAwayFromItsTargetInsteadOfAttacking()
        {
            var monster = SpawnMonster(5, 4);
            PlacePlayer(4, 4);
            await RunAwayAsync(monster);

            Assert.IsTrue(await _ai.TickAsync(monster));

            SwingsAtThePlayer(Times.Never());
            Assert.AreEqual(((short)7, (short)1), (monster.PositionX, monster.PositionY), "chase speed 9 covers 3 cells a second, each the farthest from the player");
            Assert.IsTrue(_map.Map.IsWalkable(monster.PositionX, monster.PositionY));
            Assert.AreEqual(_session.Character.VisualId, _aggro.Current(monster).TargetVisualId);
        }

        [TestMethod]
        public async Task AMonsterRunningAwayDoesNotStepAgainBeforeItsPaceAllows()
        {
            var monster = SpawnMonster(4, 4);
            PlacePlayer(3, 4);
            await RunAwayAsync(monster);
            await _ai.TickAsync(monster);
            Assert.AreEqual((byte)9, _map.LastPackets.OfType<MovePacket>().LastOrDefault()?.Speed);
            var reached = (monster.PositionX, monster.PositionY);

            World.Clock.Advance(Duration.FromMilliseconds(200));
            Assert.IsTrue(await _ai.TickAsync(monster));

            Assert.AreEqual(reached, (monster.PositionX, monster.PositionY));
        }

        [TestMethod]
        public async Task AMonsterSlowedBelowACellASecondStillRunsAway()
        {
            var monster = SpawnMonster(4, 4);
            monster.Speed = 1;
            PlacePlayer(3, 4);
            World.Clock.Advance(Duration.FromSeconds(3));
            await RunAwayAsync(monster);

            await _ai.TickAsync(monster);

            Assert.AreEqual((short)5, monster.PositionX);
        }

        [TestMethod]
        public async Task AMonsterRunningAwayGoesAroundAWallRatherThanThroughIt()
        {
            var monster = SpawnMonster(4, 2);
            PlacePlayer(5, 2);
            await RunAwayAsync(monster);

            await _ai.TickAsync(monster);

            Assert.IsTrue(_map.Map.IsWalkable(monster.PositionX, monster.PositionY));
            Assert.IsTrue(World.DistanceCalculator.GetDistance((monster.PositionX, monster.PositionY), (5, 2)) > 1);
            SwingsAtThePlayer(Times.Never());
        }

        [TestMethod]
        public async Task ACorneredMonsterStaysWithoutAttacking()
        {
            var monster = SpawnMonster(0, 0);
            PlacePlayer(1, 1);
            await RunAwayAsync(monster);

            await _ai.TickAsync(monster);

            Assert.AreEqual(((short)0, (short)0), (monster.PositionX, monster.PositionY));
            SwingsAtThePlayer(Times.Never());
        }

        [TestMethod]
        public async Task AMonsterAttacksAgainOnceItStopsRunningAway()
        {
            var monster = SpawnMonster(5, 4);
            PlacePlayer(4, 4);
            await RunAwayAsync(monster);
            await _ai.TickAsync(monster);

            World.Clock.Advance(Duration.FromSeconds(3));
            PlacePlayer((short)(monster.PositionX - 1), monster.PositionY);
            await _ai.TickAsync(monster);

            SwingsAtThePlayer(Times.Once());
        }

        // Puppet Mastery (F), the 2-second card Death Cage and Cursed Hands put on what they hit.
        private async Task RunAwayAsync(MonsterComponentBundle monster)
        {
            World.Clock.Advance(Duration.FromSeconds(1));
            _aggro.Engage(monster, _session.Character);
            await _buffs.ApplyAsync(monster, new CardDto { CardId = 2336, Duration = 20 }, new[]
            {
                new BCardDto { Type = BCardEffect.SpecialActionsRunAway.Type(), SubType = BCardEffect.SpecialActionsRunAway.SubType() }
            }, _session.Character);
        }

        private static GameObject.Map.Map TestMap()
        {
            var data = new List<byte> { 8, 0, 8, 0 };
            for (var y = 0; y < 8; y++)
            {
                data.AddRange(y is >= 1 and <= 3
                    ? new byte[] { 0, 1, 1, 1, 0, 0, 0, 0 }
                    : new byte[] { 0, 0, 0, 0, 0, 0, 0, 0 });
            }

            return new GameObject.Map.Map { MapId = 0, NameI18NKey = "pathTestMap", Data = data.ToArray() };
        }

        private MonsterComponentBundle SpawnMonster(short x, short y, Action<NpcMonsterDto>? tune = null)
        {
            _map.LoadMonsters(
                new List<MapMonsterDto> { new() { MapMonsterId = 200, MapId = 0, MapX = x, MapY = y, VNum = 1 } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { Template(tune) }));
            return _map.EnumerateMonsters().Single();
        }

        private static NpcMonsterDto Template(Action<NpcMonsterDto>? tune = null)
        {
            var template = new NpcMonsterDto
            {
                NpcMonsterVNum = 1,
                MaxHp = 100,
                MaxMp = 50,
                Level = 5,
                IsHostile = true,
                NoticeRange = 5,
                BasicRange = 1,
                BasicCooldown = 10,
                BasicHitChance = 5,
                CanWalk = true,
                Speed = 6,
            };
            tune?.Invoke(template);
            return template;
        }

        // Two peaceful monsters of one group: the first at (4,1), the second at (4,5).
        private (MonsterComponentBundle First, MonsterComponentBundle Second) SpawnGroup(GroupAttackType group,
            Action<NpcMonsterDto> tuneFirst, Action<NpcMonsterDto> tuneSecond)
        {
            NpcMonsterDto Template(short vnum, Action<NpcMonsterDto> tune)
            {
                var template = new NpcMonsterDto
                {
                    NpcMonsterVNum = vnum,
                    MaxHp = 100,
                    MaxMp = 50,
                    Level = 5,
                    IsHostile = false,
                    GroupAttack = (byte)group,
                    NoticeRange = 5,
                    BasicRange = 1,
                    BasicCooldown = 10,
                    CanWalk = true,
                    Speed = 6,
                };
                tune(template);
                return template;
            }

            _map.LoadMonsters(
                new List<MapMonsterDto>
                {
                    new() { MapMonsterId = 200, MapId = 0, MapX = 4, MapY = 1, VNum = 1 },
                    new() { MapMonsterId = 201, MapId = 0, MapX = 4, MapY = 5, VNum = 2 },
                },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { Template(1, tuneFirst), Template(2, tuneSecond) }));
            var monsters = _map.EnumerateMonsters().ToList();
            return (monsters.Single(m => m.VisualId == 200), monsters.Single(m => m.VisualId == 201));
        }

        private void SwingsAtThePlayerFrom(MonsterComponentBundle monster, Times times)
        {
            var playerId = _session.Character.VisualId;
            var monsterId = monster.VisualId;
            _battle.Verify(b => b.Hit(It.Is<IAliveEntity>(m => m.VisualId == monsterId),
                It.Is<IAliveEntity>(t => t.VisualId == playerId), It.IsAny<HitArguments>()), times);
        }

        private void ShoutsFrom(MonsterComponentBundle monster, Times times)
        {
            var monsterId = monster.VisualId;
            _chatter.Verify(c => c.ShoutAsync(It.Is<INonPlayableEntity>(e => e.VisualId == monsterId)), times);
        }

        private async Task<long> PlacePetAsync(short x, short y)
        {
            var pet = TestMates.Pet(_session.Character.CharacterId);
            _session.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(_session.Character, _map, x, y, World.Create<PartnerSkillCatalog>());
            return pet.MateTransportId;
        }

        private void PlacePlayer(short x, short y)
        {
            _session.Character.PositionX = x;
            _session.Character.PositionY = y;
        }

        private void Hurt(MonsterComponentBundle monster, IAliveEntity attacker, int damage)
        {
            monster.HitList[attacker.Entity] = damage;
            World.Create<MonsterTargetResolver>().StruckBy(monster, attacker);
        }

        private void RollsAre(int roll) => _random.Setup(r => r.Next(0, 100)).Returns(roll);

        private void AcceptSwings(bool accepted) =>
            _battle.Setup(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()))
                .ReturnsAsync(accepted);

        private void SwingsAtThePlayer(Times times)
        {
            var playerId = _session.Character.VisualId;
            _battle.Verify(b => b.Hit(It.IsAny<IAliveEntity>(), It.Is<IAliveEntity>(t => t.VisualId == playerId),
                It.Is<HitArguments>(a => a.SkillId == 0)), times);
        }
    }
}
