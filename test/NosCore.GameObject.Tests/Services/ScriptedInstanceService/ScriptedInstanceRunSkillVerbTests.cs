//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.TimeSpace;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Map;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ScriptedInstanceService
{
    [TestClass]
    public class ScriptedInstanceRunSkillVerbTests
    {
        private const short Dragon = 58;
        private const short Grunt = 59;
        private const short Dive = 1224;
        private const short Item = 1012;

        private TestWorld World;
        private MapInstance _first;
        private MapInstance _second;
        private Mock<IBattleService> _battle;

        private sealed class Script : InstanceScript
        {
            public Action<IInstanceRun>? Enter { get; init; }

            public Script() => Definition = new ScriptedInstanceDefinition { Id = 0 };

            public override void OnFirstEnter(IInstanceRun run) => Enter?.Invoke(run);
        }

        private static readonly Dictionary<short, SkillSounds> Sounds = new() { [Dive] = new SkillSounds(1722, 1723) };

        private static readonly IReadOnlyList<short> Jumps = [Dive];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _first = Room();
            _second = Room();
            World.Freeze<Mock<ISkillCatalog>>().Setup(s => s.GetSkill(Dive))
                .Returns(new SkillDto { SkillVNum = Dive, CastAnimation = 20, CastEffect = 4426, TargetType = 1, TargetRange = 4 });
            _battle = World.Freeze<Mock<IBattleService>>();
        }

        private MapInstance Room() =>
            World.MapInstanceGeneratorService.CreateMapInstance(
                new GameObject.Map.Map
                {
                    MapId = 2004,
                    NameI18NKey = "instanceRoom",
                    Data = [4, 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]
                }, Guid.NewGuid(), false, MapInstanceType.TimeSpaceInstance);

        private ScriptedInstanceRun Run(IInstanceScript script) =>
            new(World.CreateTimeSpaceRunHost(new ScriptedInstance { ScriptedInstanceId = 1, MapId = 1, PositionX = 5, PositionY = 6, LevelMinimum = 1, Logic = script }),
                script,
                new Dictionary<int, MapInstance> { [1] = _first, [2] = _second },
                new NpcMonsterCatalog([new NpcMonsterDto { NpcMonsterVNum = Dragon, MaxHp = 10, IsHostile = true, BasicCooldown = 10 },
                    new NpcMonsterDto { NpcMonsterVNum = Grunt, MaxHp = 10, IsHostile = true }]),
                new RandomProvider(), World.Clock, World.Clock, World.SessionRegistry, World.Create<AggroService>(), World.Create<ItemThrowService>(),
                NullLogger.Instance, World.LogLanguageLocalizer, World.GameLanguageLocalizer, TimeSpan.FromSeconds(30), World.ScriptVerbs);

        private async Task<ScriptedInstanceRun> RunWithADragonAsync()
        {
            var run = Run(new Script
            {
                Enter = r => r.Summon(1, new MonsterSpawn(Dragon, new Spot(0, 0), OrderedSkills: [Dive], Sounds: Sounds, Jumps: Jumps),
                    new MonsterSpawn(Grunt, new Spot(3, 3)))
            });
            await run.StartAsync();
            return run;
        }

        private MonsterComponentBundle TheDragon => _first.EnumerateMonsters().Single(m => m.VNum == Dragon);

        private async Task<ClientSession> PlayerAtAsync(short x, short y)
        {
            var session = await World.CreateSessionAsync();
            session.Character.MapInstance = _first;
            session.Character.PositionX = x;
            session.Character.PositionY = y;
            World.SessionRegistry.UpdateCharacter(session.Channel?.Id ?? string.Empty, session.Character.CharacterId, _first.MapInstanceId);
            return session;
        }

        [TestMethod]
        public async Task ASummonedMonsterKeepsTheSkillsItWaitsToBeToldAndItsSoundsAsync()
        {
            await RunWithADragonAsync();

            CollectionAssert.AreEqual(new[] { Dive }, TheDragon.HeldSkills?.ToArray());
            Assert.AreEqual(new SkillSounds(1722, 1723), TheDragon.SkillSounds?[Dive]);
            Assert.AreSame(Jumps, TheDragon.Jumps);
            Assert.IsNull(_first.EnumerateMonsters().Single(m => m.VNum == Grunt).HeldSkills);
        }

        [TestMethod]
        public async Task CastOrdersTheSkillFromTheMonstersOfThatKindOnlyAsync()
        {
            var run = await RunWithADragonAsync();

            run.Cast(1, Dragon, 1226);
            await run.TickAsync();

            Assert.AreEqual((short)1226, TheDragon.OrderedSkill);
            Assert.IsNull(_first.EnumerateMonsters().Single(m => m.VNum == Grunt).OrderedSkill);
        }

        [TestMethod]
        public async Task ALeapingMonsterWindsUpAtAPlayerAndCanNoLongerBeHitAsync()
        {
            var run = await RunWithADragonAsync();
            var player = await PlayerAtAsync(2, 1);
            _first.LastPackets.Clear();

            run.Leap(1, Dragon, Dive);
            await run.TickAsync();

            var dragon = TheDragon;
            Assert.IsTrue(dragon.NoAttack);
            Assert.AreEqual(Instant.MaxValue, dragon.CastingUntil);
            Assert.AreEqual(new Leap(Dive, VisualType.Player, player.Character.VisualId), dragon.Leap);
            PacketAssert.AreEqual(new GuriPacket { Type = GuriPacketType.CancelTarget, Argument = (uint)VisualType.Monster, EntityId = dragon.VisualId },
                _first.LastPackets.OfType<GuriPacket>().First());
            PacketAssert.AreEqual(new GuriPacket
            {
                Type = GuriPacketType.AfterSumming, Argument = (uint)VisualType.Monster, EntityId = dragon.VisualId, Value = 1722, SecondValue = 0
            }, _first.LastPackets.OfType<GuriPacket>().Last());
            PacketAssert.AreEqual(new CtPacket
            {
                VisualType = VisualType.Monster, VisualId = dragon.VisualId, TargetVisualType = VisualType.Player,
                TargetId = player.Character.VisualId, CastAnimationId = 20, CastEffect = 4426, SkillId = Dive
            }, _first.LastPackets.OfType<CtPacket>().Single());
        }

        [TestMethod]
        public async Task NobodyToLeapAtKeepsTheMonsterOnTheGroundAsync()
        {
            var run = await RunWithADragonAsync();
            _first.LastPackets.Clear();

            run.Leap(1, Dragon, Dive);
            await run.TickAsync();

            Assert.IsNull(TheDragon.Leap);
            Assert.IsFalse(TheDragon.NoAttack);
            Assert.IsFalse(_first.LastPackets.OfType<CtPacket>().Any());
        }

        [TestMethod]
        public async Task TheLandingIsMarkedWhereTheOneLeaptAtStandsByThenAsync()
        {
            var run = await RunWithADragonAsync();
            var player = await PlayerAtAsync(2, 1);
            run.Leap(1, Dragon, Dive);
            await run.TickAsync();
            player.Character.PositionX = 3;
            player.Character.PositionY = 2;
            _first.LastPackets.Clear();

            run.MarkLanding(1, Dragon, 4431);
            await run.TickAsync();
            player.Character.PositionX = 1;

            Assert.AreEqual(((short)3, (short)2), TheDragon.Leap?.Landing);
            PacketAssert.AreEqual(new GroundEffectPacket { Effect = 4431, XYCoordinates = "0", MapX = 3, MapY = 2 },
                _first.LastPackets.OfType<GroundEffectPacket>().Single());
        }

        [TestMethod]
        public async Task AMonsterThatDidNotLeapGetsNoLandingMarkAsync()
        {
            var run = await RunWithADragonAsync();
            await PlayerAtAsync(2, 1);
            _first.LastPackets.Clear();

            run.MarkLanding(1, Dragon, 4431);
            run.Land(1, Dragon);
            await run.TickAsync();

            Assert.IsFalse(_first.LastPackets.OfType<GroundEffectPacket>().Any());
            _battle.Verify(b => b.StrikeAroundItselfAsync(It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()), Times.Never);
        }

        [TestMethod]
        public async Task LandingPutsTheMonsterOnItsMarkStrikesAroundItAndLetsItBeHitAgainAsync()
        {
            var run = await RunWithADragonAsync();
            await PlayerAtAsync(3, 2);
            run.Leap(1, Dragon, Dive);
            run.MarkLanding(1, Dragon, 4431);
            await run.TickAsync();
            _first.LastPackets.Clear();
            var now = World.Clock.GetCurrentInstant();

            run.Land(1, Dragon);
            await run.TickAsync();

            var dragon = TheDragon;
            Assert.AreEqual(((short)3, (short)2), (dragon.PositionX, dragon.PositionY));
            Assert.IsNull(dragon.Leap);
            Assert.IsFalse(dragon.NoAttack);
            Assert.AreEqual(now.Plus(Duration.FromSeconds(2)), dragon.CastingUntil);
            PacketAssert.AreEqual(new GuriPacket
            {
                Type = GuriPacketType.AfterSumming, Argument = (uint)VisualType.Monster, EntityId = dragon.VisualId, Value = 1723, SecondValue = 0
            }, _first.LastPackets.OfType<GuriPacket>().Single());
            _battle.Verify(b => b.StrikeAroundItselfAsync(
                It.Is<IAliveEntity>(e => e.VisualId == dragon.VisualId), It.Is<HitArguments>(a => a.Skill != null && a.Skill.SkillVNum == Dive)), Times.Once);
        }

        [TestMethod]
        public async Task AMonsterWhoseLandingWasNeverMarkedComesDownWhereItLeftAsync()
        {
            var run = await RunWithADragonAsync();
            await PlayerAtAsync(3, 2);
            run.Leap(1, Dragon, Dive);
            await run.TickAsync();

            run.Land(1, Dragon);
            await run.TickAsync();

            Assert.AreEqual(((short)0, (short)0), (TheDragon.PositionX, TheDragon.PositionY));
            _battle.Verify(b => b.StrikeAroundItselfAsync(It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()), Times.Once);
        }

        [TestMethod]
        public async Task LootIsThrownFromTheCellTheMonsterFellOnAsync()
        {
            var run = await RunWithADragonAsync();
            World.Freeze<Mock<IScriptedInstanceService>>().Setup(s => s.GetRun(_first.MapInstanceId)).Returns(run);
            var dragon = TheDragon;
            dragon.PositionX = 2;
            dragon.PositionY = 3;
            await World.Create<TimeSpaceProgressHandler>().Handle(new EntityDiedEvent(dragon, null));

            run.ThrowWhereFell(1, Dragon, 0, new ItemPile(Item, 2, 3));
            await run.TickAsync();

            var throws = _first.LastPackets.OfType<ThrowPacket>().ToList();
            Assert.AreEqual(2, throws.Count);
            Assert.IsTrue(throws.All(t => t.FromX == 2 && t.FromY == 3 && t.VNum == Item));
        }

        [TestMethod]
        public async Task NothingIsThrownForAMonsterThatNeverFellInThatRoomAsync()
        {
            var run = await RunWithADragonAsync();
            await run.MonsterKilledAsync(_first.MapInstanceId, Dragon, fellAt: new Spot(2, 3));

            run.ThrowWhereFell(1, Grunt, 0, new ItemPile(Item, 2, 3));
            run.ThrowWhereFell(2, Dragon, 0, new ItemPile(Item, 2, 3));
            await run.TickAsync();

            Assert.IsFalse(_first.GetMapItemBundles().Any());
            Assert.IsFalse(_second.GetMapItemBundles().Any());
        }
    }
}
