//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class AreaAndTargetListSkillTests
    {
        private TestWorld World;
        private ClientSession _caster;
        private ClientSession _bystander;
        private MapInstance _map;
        private IReadOnlyList<MonsterComponentBundle> _monsters;
        private IReadOnlyList<IAliveEntity> _resolved;

        private Mock<ISkillResolver> _skillResolver;
        private Mock<ITargetResolver> _targetResolver;
        private Mock<IHitQueue> _hitQueue;
        private GameObject.Services.BattleService.BattleService _service;
        private readonly List<IAliveEntity> _hitEntities = new();
        private IAliveEntity _origin;
        private readonly Dictionary<long, IAliveEntity> _named = new();
        private bool _accepted;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _caster = await World.CreateSessionAsync();
            _bystander = await World.CreateSessionAsync();
            _map = World.GetBaseMap(0);
            _caster.Character.MapInstance = _map;
            _bystander.Character.MapInstance = _map;

            _skillResolver = World.Freeze<Mock<ISkillResolver>>();
            _targetResolver = World.Freeze<Mock<ITargetResolver>>();
            _hitQueue = World.Freeze<Mock<IHitQueue>>();
            _hitQueue.Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>()))
                .Callback<HitRequest>(r => _hitEntities.Add(r.Target))
                .ReturnsAsync(new HitOutcome(HitStatus.Landed, 10, SuPacketHitMode.SuccessAttack, false));
            _service = World.Create<GameObject.Services.BattleService.BattleService>();
            _origin = _caster.Character;
        }

        private static SkillInfo GroundSkill(byte targetRange) => new(
            SkillVnum: 1, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
            Type: 0, HitType: TargetHitType.ZoneHit, Range: 8, TargetRange: targetRange, TargetType: 0,
            Element: 0, MpCost: 0, BCards: Array.Empty<BCardDto>());

        [TestMethod]
        public async Task AGroundSkillHitsOnlyTheMonstersInsideItsArea()
        {
            await new Spec("A ground skill cast at a cell hits the monsters within its target range of that cell and no others")
                .Given(MonstersStandAt_, new[] { (10, 10), (12, 11), (14, 10), (10, 20) })
                .When(TheCasterResolvesAGroundSkillOfTargetRange_At_, (byte)2, (10, 10))
                .Then(TheMonstersHitShouldBe_, new[] { 0, 1 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGroundSkillSkipsDeadMonsters()
        {
            await new Spec("A dead monster inside the area is not a target")
                .Given(MonstersStandAt_, new[] { (10, 10), (11, 10) })
                .And(Monster_IsDead, 1)
                .When(TheCasterResolvesAGroundSkillOfTargetRange_At_, (byte)2, (10, 10))
                .Then(TheMonstersHitShouldBe_, new[] { 0 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGroundSkillNeverHitsAFriendlyPlayer()
        {
            await new Spec("A player standing in a player's ground skill is not hit, and neither is the caster")
                .Given(MonstersStandAt_, new[] { (10, 10) })
                .And(TheBystanderStandsAt_, (11, 10))
                .And(TheCasterStandsAt_, (10, 11))
                .When(TheCasterResolvesAGroundSkillOfTargetRange_At_, (byte)2, (10, 10))
                .Then(NoPlayerShouldBeHit)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATeleportGroundSkillMovesTheCasterToTheCell()
        {
            await new Spec("A ground skill that teleports puts the caster on the cell before it lands there")
                .Given(TheSkillResolvesWithCards_, new[] { TeleportCard })
                .WhenAsync(CastingAtTheCell_, (6, 6))
                .Then(TheCasterShouldStandAt_, (6, 6))
                .And(TheMapShouldSeeTheTeleportBeforeTheLanding)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATeleportGroundSkillAimedAtAWallLeavesTheCasterInPlace()
        {
            await new Spec("A teleport onto a cell nobody can stand on does not move the caster")
                .Given(TheSkillResolvesWithCards_, new[] { TeleportCard })
                .WhenAsync(CastingAtTheCell_, (2, 3))
                .Then(TheCasterShouldStandAt_, (2, 2))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGroundSkillWithoutTeleportLeavesTheCasterInPlace()
        {
            await new Spec("Any other ground skill leaves the caster where it stood")
                .Given(TheSkillResolvesWithCards_, Array.Empty<BCardDto>())
                .WhenAsync(CastingAtTheCell_, (6, 6))
                .Then(TheCasterShouldStandAt_, (2, 2))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAreaCastHitsEveryResolvedTarget()
        {
            await new Spec("An area cast sends one hit per entity in the area and is accepted")
                .Given(TheSkillResolves)
                .And(TheAreaHolds_Targets, 3)
                .WhenAsync(CastingAtACell)
                .Then(TheCastShouldBeAccepted_, true)
                .And(_HitsShouldBeSent, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAreaCastOnEmptyGroundIsStillACast()
        {
            await new Spec("A ground skill that lands on nobody is still accepted, so it costs its mana and cooldown")
                .Given(TheSkillResolves)
                .And(TheAreaHolds_Targets, 0)
                .WhenAsync(CastingAtACell)
                .Then(TheCastShouldBeAccepted_, true)
                .And(_HitsShouldBeSent, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAreaCastIsAnnouncedAtItsCell()
        {
            await new Spec("A ground skill shows its cast with ct_n and its landing on the cell with bs, without a cast time")
                .Given(TheSkillResolves)
                .And(TheAreaHolds_Targets, 1)
                .WhenAsync(CastingAtACell)
                .Then(TheMapShouldSeeTheCastThenTheLandingAt_, (10, 10))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHitIsDrawnWithTheSkillsOwnEffect()
        {
            await new Spec("The hit line carries the skill's effect, not its cast effect")
                .Given(TheSkillResolvesWithEffect_AndCastEffect_, (short)513, (short)-1)
                .And(AMonsterStandsInTheArea)
                .WhenAsync(CastingAtACell)
                .Then(TheHitShouldBeDrawnWithEffect_, (short)513)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADeadCasterCannotCastAtACell()
        {
            await new Spec("A dead caster's area cast is refused before anything is hit")
                .Given(TheSkillResolves)
                .And(TheAreaHolds_Targets, 2)
                .And(TheCasterIsDead)
                .WhenAsync(CastingAtACell)
                .Then(TheCastShouldBeAccepted_, false)
                .And(_HitsShouldBeSent, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASingleTargetSkillCannotBeCastAtACell()
        {
            await new Spec("A skill with neither an area hit type nor a target range is refused as a ground cast")
                .Given(TheSkillResolvesAsSingleTarget)
                .And(TheAreaHolds_Targets, 3)
                .WhenAsync(CastingAtACell)
                .Then(TheCastShouldBeAccepted_, false)
                .And(_HitsShouldBeSent, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASingleTargetSkillIgnoresTheListedTargets()
        {
            await new Spec("A skill with neither an area hit type nor a target range only hits its own target")
                .Given(TheSkillResolvesAsSingleTarget)
                .WhenAsync(CastingOnMonster1Listing_, new[] { Monster(2), Monster(3) })
                .Then(TheCastShouldBeAccepted_, true)
                .And(TheTargetsHitShouldBe_, new long[] { 1 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ListedTargetsAreHitOnceAfterTheMainTarget()
        {
            await new Spec("Each listed target is hit once after the main target, even when listed twice or listed as the main target")
                .Given(TheSkillResolves)
                .WhenAsync(CastingOnMonster1Listing_, new[] { Monster(2), Monster(2), Monster(1) })
                .Then(TheCastShouldBeAccepted_, true)
                .And(TheTargetsHitShouldBe_, new long[] { 1, 2 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ListedDeadFriendlyAndFarAwayTargetsAreSkipped()
        {
            await new Spec("Dead monsters, players and targets on another map are dropped from the list")
                .Given(TheSkillResolves)
                .WhenAsync(CastingOnMonster1Listing_, new[] { Monster(2, hp: 0), Player(3), Monster(4, onOtherMap: true), Monster(5) })
                .Then(TheCastShouldBeAccepted_, true)
                .And(TheTargetsHitShouldBe_, new long[] { 1, 5 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonstersSplashSkillAlsoHitsWhatStandsAroundItsTarget()
        {
            await new Spec("A monster sends no target list, so its splash skill finds what stands around its target itself")
                .Given(AMonsterCastsASplashSkill)
                .And(Monster_StandsBesideTheTarget, 2L)
                .WhenAsync(TheCasterHitsThePlayer)
                .Then(TheCastShouldBeAccepted_, true)
                .And(_HitsShouldBeSent, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayersSplashSkillAlsoHitsWhatStandsAroundItsTarget()
        {
            await new Spec("A player's client sends no target list for a splash around the target, so the server finds what it reaches")
                .Given(TheSkillResolvesAsASplash)
                .And(Monster_StandsBesideTheTarget, 2L)
                .WhenAsync(CastingOnMonster1Listing_, Array.Empty<IAliveEntity>())
                .Then(TheTargetsHitShouldBe_, new long[] { 1, 2 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayersSplashSkillThatCameWithATargetListHitsWhatWasListed()
        {
            await new Spec("When the client does list targets for a splash, those are what it hits")
                .Given(TheSkillResolvesAsASplash)
                .And(Monster_StandsBesideTheTarget, 2L)
                .WhenAsync(CastingOnMonster1Listing_, new[] { Monster(3) })
                .Then(TheTargetsHitShouldBe_, new long[] { 1, 3 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASplashSkillWithoutAnAreaAlsoHitsWhatSharesItsTargetsCell()
        {
            await new Spec("A splash whose area is 0, such as Energy Bolt, still strikes the other monsters on its target's cell")
                .Given(TheSkillResolvesAsASplashWithoutAnArea)
                .And(Monster_StandsBesideTheTarget, 2L)
                .WhenAsync(CastingOnMonster1Listing_, Array.Empty<IAliveEntity>())
                .Then(TheTargetsHitShouldBe_, new long[] { 1, 2 })
                .ExecuteAsync();
        }

        private void TheSkillResolvesAsASplashWithoutAnArea() =>
            _skillResolver.Setup(r => r.Resolve(_origin, 1L)).Returns(SplashSkill with { TargetRange = 0 });

        private static SkillInfo SplashSkill => GroundSkill(2) with
        {
            HitType = TargetHitType.SingleTargetHitCombo, TargetType = SkillReach.TargetedSkill,
        };

        private void TheSkillResolvesAsASplash() =>
            _skillResolver.Setup(r => r.Resolve(_origin, 1L)).Returns(SplashSkill);

        private void AMonsterCastsASplashSkill()
        {
            _origin = World.SpawnMonster(map: _map);
            _bystander.Character.PositionX = 10;
            _bystander.Character.PositionY = 10;
            _origin.PositionX = 11;
            _origin.PositionY = 10;
            TheSkillResolvesAsASplash();
            _targetResolver.Setup(r => r.Resolve(_origin, It.IsAny<IAliveEntity>(), It.IsAny<SkillInfo>()))
                .Returns<IAliveEntity, IAliveEntity, SkillInfo>((_, target, _) => new List<IAliveEntity> { target });
        }

        private void Monster_StandsBesideTheTarget(long name)
        {
            var beside = Monster(name);
            _targetResolver.Setup(r => r.ResolveArea(_origin, _map, It.IsAny<short>(), It.IsAny<short>(), It.IsAny<SkillInfo>()))
                .Returns(new List<IAliveEntity> { beside });
        }

        private async Task TheCasterHitsThePlayer()
        {
            _accepted = await _service.Hit(_origin, _bystander.Character, new HitArguments { SkillId = 1 });
        }

        private void MonstersStandAt_((int X, int Y)[] cells)
        {
            var template = new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 100, MaxMp = 50, Level = 5 };
            _map.LoadMonsters(
                cells.Select((cell, i) => new MapMonsterDto { MapMonsterId = 200 + i, MapId = 0, MapX = (short)cell.X, MapY = (short)cell.Y, VNum = 1 }).ToList(),
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { template }));
            _monsters = _map.EnumerateMonsters().OrderBy(m => m.VisualId).ToList();
        }

        private void Monster_IsDead(int index)
        {
            var monster = _monsters[index];
            monster.Hp = 0;
            monster.IsAlive = false;
        }

        private void TheBystanderStandsAt_((int X, int Y) cell)
        {
            _bystander.Character.PositionX = (short)cell.X;
            _bystander.Character.PositionY = (short)cell.Y;
        }

        private void TheCasterStandsAt_((int X, int Y) cell)
        {
            _caster.Character.PositionX = (short)cell.X;
            _caster.Character.PositionY = (short)cell.Y;
        }

        private void TheCasterResolvesAGroundSkillOfTargetRange_At_(byte targetRange, (int X, int Y) cell)
        {
            _resolved = new TargetResolver(World.SessionRegistry)
                .ResolveArea(_caster.Character, _map, (short)cell.X, (short)cell.Y, GroundSkill(targetRange));
        }

        private void TheMonstersHitShouldBe_(int[] indexes)
        {
            CollectionAssert.AreEquivalent(
                indexes.Select(i => _monsters[i].VisualId).ToArray(),
                _resolved.Where(t => t.VisualType == VisualType.Monster).Select(t => t.VisualId).ToArray());
        }

        private void NoPlayerShouldBeHit()
        {
            Assert.IsFalse(_resolved.Any(t => t.VisualType == VisualType.Player));
        }

        private void TheSkillResolves()
        {
            _skillResolver.Setup(r => r.Resolve(_origin, 1L)).Returns(GroundSkill(2));
        }

        private void TheSkillResolvesWithEffect_AndCastEffect_(short effect, short castEffect)
        {
            _skillResolver.Setup(r => r.Resolve(_origin, 1L))
                .Returns(GroundSkill(2) with { Effect = effect, CastEffect = castEffect });
        }

        private void AMonsterStandsInTheArea()
        {
            _targetResolver.Setup(r => r.ResolveArea(_origin, _map, 10, 10, It.IsAny<SkillInfo>()))
                .Returns(new List<IAliveEntity> { Monster(10) });
        }

        private static readonly BCardDto TeleportCard = new() { Type = BCardType.CardType.FairyXpIncrease, SubType = 11 };

        private void TheSkillResolvesWithCards_(BCardDto[] cards)
        {
            _origin.PositionX = 2;
            _origin.PositionY = 2;
            _skillResolver.Setup(r => r.Resolve(_origin, 1L)).Returns(GroundSkill(0) with
            {
                HitType = TargetHitType.SingleTargetHit, TargetType = SkillReach.GroundSkill, BCards = cards,
            });
        }

        private async Task CastingAtTheCell_((int X, int Y) cell)
        {
            _targetResolver.Setup(r => r.ResolveArea(_origin, _map, It.IsAny<short>(), It.IsAny<short>(), It.IsAny<SkillInfo>()))
                .Returns(new List<IAliveEntity>());
            _accepted = await _service.HitArea(_origin, (short)cell.X, (short)cell.Y, new HitArguments { SkillId = 1 });
        }

        private void TheCasterShouldStandAt_((int X, int Y) cell) =>
            Assert.AreEqual(((short)cell.X, (short)cell.Y), (_origin.PositionX, _origin.PositionY));

        private void TheMapShouldSeeTheTeleportBeforeTheLanding()
        {
            var packets = _map.LastPackets.Where(p => p is TpPacket or BsPacket).ToList();
            Assert.IsInstanceOfType<TpPacket>(packets[0]);
            Assert.IsInstanceOfType<BsPacket>(packets[1]);
        }

        private void TheSkillResolvesAsSingleTarget()
        {
            _skillResolver.Setup(r => r.Resolve(_origin, 1L))
                .Returns(GroundSkill(0) with { HitType = TargetHitType.SingleTargetHit });
        }

        private void TheAreaHolds_Targets(int count)
        {
            var targets = Enumerable.Range(0, count)
                .Select(i => (IAliveEntity)World.SpawnMonster())
                .ToList();
            _targetResolver.Setup(r => r.ResolveArea(_origin, _map, 10, 10, It.IsAny<SkillInfo>())).Returns(targets);
        }

        private void TheCasterIsDead()
        {
            _caster.Character.Hp = 0;
            _caster.Character.IsAlive = false;
        }

        private async Task CastingAtACell()
        {
            _accepted = await _service.HitArea(_origin, 10, 10, new HitArguments { SkillId = 1 });
        }

        // Monsters are named by a number of the test's own; the map hands out their real ids.
        private IAliveEntity Monster(long name, int hp = 100, bool onOtherMap = false)
        {
            if (!_named.TryGetValue(name, out var monster))
            {
                monster = World.SpawnMonster(hp, map: onOtherMap ? World.GetBaseMap(TestWorld.ShopMapId) : _map);
                _named[name] = monster;
            }
            return monster;
        }

        private IAliveEntity Player(long name) => _named[name] = _bystander.Character;

        private async Task CastingOnMonster1Listing_(IAliveEntity[] listed)
        {
            var main = Monster(1);
            _targetResolver.Setup(r => r.Resolve(_origin, main, It.IsAny<SkillInfo>())).Returns(new List<IAliveEntity> { main });
            _accepted = await _service.Hit(_origin, main, new HitArguments { SkillId = 1, ListedTargets = listed });
        }

        private void TheMapShouldSeeTheCastThenTheLandingAt_((int X, int Y) cell)
        {
            var packets = _map.LastPackets.Where(p => p is CtNPacket or BsPacket).ToList();
            Assert.IsInstanceOfType<CtNPacket>(packets[0]);
            var landing = packets.OfType<BsPacket>().Single();
            Assert.AreEqual(((short)cell.X, (short)cell.Y, (long)1), (landing.MapX, landing.MapY, landing.SkillVnum));
        }

        private void TheHitShouldBeDrawnWithEffect_(short effect)
        {
            Assert.AreEqual(effect, _map.LastPackets.OfType<SuPacket>().Single().SkillEffect);
        }

        private void TheCastShouldBeAccepted_(bool accepted)
        {
            Assert.AreEqual(accepted, _accepted);
        }

        private void _HitsShouldBeSent(int count)
        {
            Assert.HasCount(count, _hitEntities);
        }

        private void TheTargetsHitShouldBe_(long[] ids)
        {
            CollectionAssert.AreEqual(ids.Select(id => _named[id].VisualId).ToArray(), _hitEntities.Select(t => t.VisualId).ToArray());
        }
    }
}
