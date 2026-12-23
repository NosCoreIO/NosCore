//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class KnockBackTests
    {
        private TestWorld World;
        private ClientSession Attacker;
        private ClientSession Target;
        private CombatStats TargetStats = new();
        private int Roll;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Attacker = await World.CreateSessionAsync();
            Target = await World.CreateSessionAsync();
            Attacker.Character.PositionX = 4;
            Attacker.Character.PositionY = 5;
            Target.Character.PositionX = 5;
            Target.Character.PositionY = 5;

            World.Freeze<Mock<IDamageCalculator>>()
                .Setup(c => c.Calculate(It.IsAny<CombatStats>(), It.IsAny<CombatStats>(), It.IsAny<SkillInfo>()))
                .Returns(new DamageResult(100, SuPacketHitMode.SuccessAttack));
            World.Freeze<Mock<IBattleStatsProvider>>()
                .Setup(s => s.GetStats(It.IsAny<GameObject.Ecs.Interfaces.IAliveEntity>()))
                .Returns(() => TargetStats);
            World.Freeze<Mock<IRandomProvider>>()
                .Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>()))
                .Returns(() => Roll);
        }

        private static BCardDto Card(BCardEffect effect, short first, short second, short third = 0) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second, ThirdData = third };

        private Task HitWithAsync(params BCardDto[] bCards) => HitWithAsync(true, bCards);

        private Task HitWithAsync(bool primary, params BCardDto[] bCards) =>
            World.Create<HitQueue>().EnqueueAsync(new HitRequest(
                Origin: Attacker.Character,
                Target: Target.Character,
                Skill: new SkillInfo(1, 1, 0, 0, 0, 0, 0, TargetHitType.SingleTargetHit, 0, 0, 0, 0, 0, bCards),
                IsPrimaryTarget: primary,
                Completion: new TaskCompletionSource<HitOutcome>(TaskCreationOptions.RunContinuationsAsynchronously),
                Cancellation: CancellationToken.None));

        private static void TheMapShouldSeeTheSlide(IAliveEntity entity, byte unknown6, short? unknown8)
        {
            var map = entity.MapInstance;
            Assert.IsNotNull(map);
            PacketAssert.AreEqual(new GuriForcedMovePacket
            {
                VisualType = entity.VisualType,
                VisualId = entity.VisualId,
                X = entity.PositionX,
                Y = entity.PositionY,
                Unknown6 = unknown6,
                Unknown8 = unknown8,
                IsPlayer = entity.VisualType == VisualType.Player,
            }, map.LastPackets.OfType<GuriForcedMovePacket>().Single());
            Assert.IsFalse(map.LastPackets.OfType<TpPacket>().Any(), "a forced move slides rather than snaps");
        }

        [TestMethod]
        public async Task APushBackChancePushesTheTargetAway()
        {
            Roll = 59;

            await HitWithAsync(Card(BCardEffect.JumpBackPushPushBackChance, 60, 2));

            Assert.AreEqual(7, Target.Character.PositionX);
            Assert.AreEqual(5, Target.Character.PositionY);
            TheMapShouldSeeTheSlide(Target.Character, 2, null);
        }

        [TestMethod]
        public async Task APullDrawsTheTargetInAndSlidesItThere()
        {
            Target.Character.PositionX = 8;

            await HitWithAsync(Card(BCardEffect.SpecialActionsDrawEnemies, 1, 8));

            Assert.AreEqual(5, Target.Character.PositionX);
            TheMapShouldSeeTheSlide(Target.Character, 8, null);
        }

        [TestMethod]
        [DataRow(BCardEffect.SpecialActionsPushBack, (short)1, (short)2)]
        [DataRow(BCardEffect.SpecialActionsDrawEnemies, (short)1, (short)4)]
        [DataRow(BCardEffect.JumpBackPushPushBackChance, (short)100, (short)2)]
        public async Task AMovedTargetShowsTheEffectEvenWhereItCannotMove(BCardEffect effect, short first, short second)
        {
            await HitWithAsync(Card(effect, first, second));

            PacketAssert.AreEqual(new EffectPacket { EffectType = VisualType.Player, VisualEntityId = Target.Character.VisualId, Id = 212 },
                Target.Character.MapInstance.LastPackets.OfType<EffectPacket>().Single());
        }

        [TestMethod]
        [DataRow(BCardEffect.SpecialActionsDrawEnemies, (short)1, (short)2, (short)1)]
        [DataRow(BCardEffect.JumpBackPushJumpBackChance, (short)100, (short)2, (short)0)]
        public async Task AQuietPullOrTheCastersOwnJumpShowsNoEffect(BCardEffect effect, short first, short second, short third)
        {
            await HitWithAsync(Card(effect, first, second, third));

            Assert.IsFalse(Target.Character.MapInstance.LastPackets.OfType<EffectPacket>().Any());
        }

        [TestMethod]
        [DataRow(0, 5)]
        [DataRow(30, 5)]
        [DataRow(100, 8)]
        public async Task EnemiesPulledTogetherEndUpOnTheSameCell(int resistance, int x)
        {
            Roll = 40;
            Target.Character.PositionX = 8;

            await SkillMovement.PullToAsync(World.Random.Object, Target.Character, 5, 5, resistance);

            Assert.AreEqual(x, Target.Character.PositionX);
        }

        [TestMethod]
        public async Task AFailedRollSendsNoSlide()
        {
            Roll = 60;

            await HitWithAsync(Card(BCardEffect.JumpBackPushPushBackChance, 60, 2));

            Assert.IsFalse(Target.Character.MapInstance.LastPackets.OfType<GuriForcedMovePacket>().Any());
        }

        [TestMethod]
        public async Task AFailedRollLeavesTheTargetInPlace()
        {
            Roll = 60;

            await HitWithAsync(Card(BCardEffect.JumpBackPushPushBackChance, 60, 2));

            Assert.AreEqual(5, Target.Character.PositionX);
        }

        [TestMethod]
        public async Task ThePvpOnlyPushLeavesAMonsterTargetAlone()
        {
            var monster = World.GetBaseMap(TestWorld.TestMapId)
                .SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 100 }, 5, 5, false);

            await World.Create<HitQueue>().EnqueueAsync(new HitRequest(
                Origin: Attacker.Character,
                Target: monster,
                Skill: new SkillInfo(1, 1, 0, 0, 0, 0, 0, TargetHitType.SingleTargetHit, 0, 0, 0, 0, 0,
                    new[] { Card(BCardEffect.JumpBackPushPushBackChanceNegated, 100, 2) }),
                IsPrimaryTarget: true,
                Completion: new TaskCompletionSource<HitOutcome>(TaskCreationOptions.RunContinuationsAsynchronously),
                Cancellation: CancellationToken.None));

            Assert.AreEqual(5, monster.PositionX);
        }

        [TestMethod]
        public async Task AMonsterIsPushedFromWhereItStandsNotFromItsSpawn()
        {
            Attacker.Character.PositionX = 2;
            var monster = World.GetBaseMap(TestWorld.TestMapId)
                .SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 1000 }, 3, 5, false);
            monster.PositionX = 5;

            await World.Create<HitQueue>().EnqueueAsync(new HitRequest(
                Origin: Attacker.Character,
                Target: monster,
                Skill: new SkillInfo(1, 1, 0, 0, 0, 0, 0, TargetHitType.SingleTargetHit, 0, 0, 0, 0, 0,
                    new[] { Card(BCardEffect.SpecialActionsPushBack, 1, 2) }),
                IsPrimaryTarget: true,
                Completion: new TaskCompletionSource<HitOutcome>(TaskCreationOptions.RunContinuationsAsynchronously),
                Cancellation: CancellationToken.None));

            Assert.AreEqual(6, monster.PositionX);
            TheMapShouldSeeTheSlide(monster, 2, null);
        }

        [TestMethod]
        [DataRow(BCardEffect.SpecialActionsPushBack, (short)1, (short)0)]
        [DataRow(BCardEffect.JumpBackPushPushBackChance, (short)100, (short)2)]
        public async Task AMonsterThatCannotBeMovedStaysWhereItIs(BCardEffect effect, short first, short second)
        {
            var monster = World.GetBaseMap(TestWorld.TestMapId)
                .SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 1000, CantBeMoved = true }, 5, 5, false);

            await HitMonsterWithAsync(monster, Card(effect, first, second));

            Assert.AreEqual(5, monster.PositionX);
            Assert.IsFalse(monster.MapInstance.LastPackets.OfType<GuriForcedMovePacket>().Any());
        }

        [TestMethod]
        public async Task AMonsterThatCannotBeMovedIsNotDrawnIn()
        {
            var monster = World.GetBaseMap(TestWorld.TestMapId)
                .SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 1000, CantBeMoved = true }, 8, 5, false);

            await HitMonsterWithAsync(monster, Card(BCardEffect.SpecialActionsDrawEnemies, 1, 0));

            Assert.AreEqual(8, monster.PositionX);
        }

        private Task HitMonsterWithAsync(IAliveEntity monster, params BCardDto[] bCards) =>
            World.Create<HitQueue>().EnqueueAsync(new HitRequest(
                Origin: Attacker.Character,
                Target: monster,
                Skill: new SkillInfo(1, 1, 0, 0, 0, 0, 0, TargetHitType.SingleTargetHit, 0, 0, 0, 0, 0, bCards),
                IsPrimaryTarget: true,
                Completion: new TaskCompletionSource<HitOutcome>(TaskCreationOptions.RunContinuationsAsynchronously),
                Cancellation: CancellationToken.None));

        [TestMethod]
        public async Task ThePvpOnlyPushMovesAPlayer()
        {
            await HitWithAsync(Card(BCardEffect.JumpBackPushPushBackChanceNegated, 100, 1));

            Assert.AreEqual(6, Target.Character.PositionX);
        }

        [TestMethod]
        public async Task AJumpBackMovesTheAttackerOnlyOffItsMainTarget()
        {
            await HitWithAsync(false, Card(BCardEffect.JumpBackPushMoveBackChanceNegated, 100, 2));

            Assert.AreEqual(4, Attacker.Character.PositionX);
        }

        [TestMethod]
        public async Task APullStillDrawsInATargetBesideTheMainOne()
        {
            Target.Character.PositionX = 8;

            await HitWithAsync(false, Card(BCardEffect.SpecialActionsDrawEnemies, 1, 0));

            Assert.AreEqual(5, Target.Character.PositionX);
        }

        [TestMethod]
        public async Task AJumpBackMovesTheAttackerAwayFromTheTarget()
        {
            await HitWithAsync(Card(BCardEffect.JumpBackPushJumpBackChance, 100, 2));

            Assert.AreEqual(2, Attacker.Character.PositionX);
            Assert.AreEqual(5, Target.Character.PositionX);
            TheMapShouldSeeTheSlide(Attacker.Character, 2, null);
        }

        [TestMethod]
        public async Task ResistanceToForcedMovementKeepsTheTargetInPlace()
        {
            TargetStats = new CombatStats { ForcedMovementResistance = 100 };

            await HitWithAsync(Card(BCardEffect.JumpBackPushPushBackChance, 100, 2));

            Assert.AreEqual(5, Target.Character.PositionX);
        }

        [TestMethod]
        public async Task ResistanceDoesNotStopTheAttackersOwnJump()
        {
            TargetStats = new CombatStats { ForcedMovementResistance = 100 };

            await HitWithAsync(Card(BCardEffect.JumpBackPushJumpBackChance, 100, 1));

            Assert.AreEqual(3, Attacker.Character.PositionX);
        }
    }
}
