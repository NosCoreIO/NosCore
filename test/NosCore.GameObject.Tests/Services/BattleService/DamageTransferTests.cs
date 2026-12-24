//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class DamageTransferTests
    {
        private TestWorld World;
        private ClientSession Protector;
        private ClientSession Protected;
        private IAliveEntity Monster;
        private Mock<IBuffService> Buffs;
        private readonly List<IPacket> Broadcast = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Protector = await World.CreateSessionAsync();
            Protected = await World.CreateSessionAsync();
            Protector.Character.MaxHp = 2000;
            Protector.Character.Hp = 2000;
            Monster = World.SpawnMonster(1000, maxHp: 1000);
            var mapSessions = new Mock<ISessionGroup>();
            mapSessions.Setup(s => s.Broadcast(It.IsAny<IPacket[]>()))
                .Callback<IPacket[]>(packets => Broadcast.AddRange(packets))
                .Returns(Task.CompletedTask);
            Protected.Character.MapInstance.Sessions = mapSessions.Object;
            Buffs = World.Freeze<Mock<IBuffService>>();
            World.Inject(ManaShieldMock.Shieldless());
            World.Inject(ManaShieldMock.Armourless());
            CircleFrom(Protector.Character);
        }

        private void CircleFrom(IAliveEntity caster) =>
            Buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>()))
                .Returns([
                    new BuffInstance(531, BuffType.Good, caster, Instant.MinValue, Instant.MaxValue,
                    [
                        new BCardDto
                        {
                            Type = BCardEffect.DamageConvertingSkillTransferInflictedDamage.Type(),
                            SubType = BCardEffect.DamageConvertingSkillTransferInflictedDamage.SubType(),
                            FirstData = 75,
                            SecondData = -75,
                        },
                    ]),
                ]);

        private Task<int> Blow(int damage) =>
            World.Create<DamageTransferService>().TransferAsync(Monster, Protected.Character, damage);

        [TestMethod]
        public async Task TheProtectorTakesThreeQuartersRoundedDown()
        {
            Assert.AreEqual(1404, await Blow(1873));

            Assert.AreEqual(2000 - 1404, Protector.Character.Hp);
        }

        [TestMethod]
        public async Task TheMapSeesTheShareLandOnTheProtectorAndThenTheCircleFlash()
        {
            await Blow(1000);

            Assert.HasCount(2, Broadcast);
            PacketAssert.AreEqual(new SuPacket
            {
                VisualType = VisualType.Monster,
                VisualId = Monster.VisualId,
                TargetVisualType = VisualType.Player,
                TargetId = Protector.Character.VisualId,
                SkillVnum = null,
                AttackAnimation = null,
                SkillEffect = 1047,
                PositionX = -1,
                PositionY = -1,
                TargetIsAlive = true,
                HpPercentage = 62,
                Damage = 750,
                HitMode = SuPacketHitMode.SuccessAttack,
                SkillTypeMinusOne = 1,
            }, (SuPacket)Broadcast[0]);
            PacketAssert.AreEqual(Protected.Character.GenerateEff(4345), (EffectPacket)Broadcast[1]);
        }

        [TestMethod]
        public async Task AShareAboveTheProtectorsHpLeavesTheProtectorStanding()
        {
            Protector.Character.Hp = 100;

            Assert.AreEqual(750, await Blow(1000));

            Assert.AreEqual(1, Protector.Character.Hp);
            Assert.IsTrue(Protector.Character.IsAlive);
        }

        [TestMethod]
        [DataRow(0, 0)]
        [DataRow(100, 1)]
        public async Task TheShareCountsForCardsThatEndOnDamageOnlyWhenItTakesHp(int throughTheShield, int counted)
        {
            var shield = new Mock<IManaShieldService>();
            shield.Setup(s => s.AbsorbAsync(It.IsAny<IAliveEntity>(), It.IsAny<int>())).ReturnsAsync(throughTheShield);
            World.Inject(shield.Object);

            await Blow(1000);

            Assert.AreEqual(2000 - throughTheShield, Protector.Character.Hp);
            Buffs.Verify(b => b.CountDamageTakenAsync(It.IsAny<IAliveEntity>(), It.IsAny<int>()),
                Times.Exactly(counted));
            var protectorId = Protector.Character.CharacterId;
            Buffs.Verify(b => b.CountDamageTakenAsync(It.Is<IAliveEntity>(e => e.VisualId == protectorId), throughTheShield), Times.Exactly(counted));
        }

        [TestMethod]
        public async Task ACircleTheTargetCastOnItselfTakesNothing()
        {
            CircleFrom(Protected.Character);

            Assert.AreEqual(0, await Blow(1000));

            Assert.IsEmpty(Broadcast);
        }

        [TestMethod]
        public async Task AFallenProtectorTakesNothing()
        {
            Protector.Character.IsAlive = false;

            Assert.AreEqual(0, await Blow(1000));
        }

        [TestMethod]
        public async Task ACardWhoseCasterIsGoneLeavesTheWholeBlowToTheTarget()
        {
            var gone = World.SpawnMonster(1001);
            CircleFrom(gone);
            Protected.Character.MapInstance.EcsWorld.DestroyEntity(gone.Entity);

            Assert.AreEqual(0, await Blow(1000));
        }

        [TestMethod]
        public async Task AProtectorThatCannotBeHurtTakesNothing()
        {
            Buffs.Setup(b => b.HasEffect(It.IsAny<IAliveEntity>(), BCardEffect.NoDefeatAndNoDamageNeverReceiveDamage)).Returns(true);

            Assert.AreEqual(0, await Blow(1000));

            Assert.AreEqual(2000, Protector.Character.Hp);
        }

        [TestMethod]
        public async Task AProtectorOnAnotherMapTakesNothing()
        {
            CircleFrom((await (await TestWorld.CreateAsync()).CreateSessionAsync()).Character);

            Assert.AreEqual(0, await Blow(1000));
        }

        [TestMethod]
        public async Task TheTargetLosesOnlyWhatTheProtectorLeaves()
        {
            World.Freeze<Mock<IBattleStatsProvider>>().Setup(s => s.GetStats(It.IsAny<IAliveEntity>())).Returns(new CombatStats());
            World.Freeze<Mock<IDamageCalculator>>()
                .Setup(c => c.Calculate(It.IsAny<CombatStats>(), It.IsAny<CombatStats>(), It.IsAny<SkillInfo>()))
                .Returns(new DamageResult(400, SuPacketHitMode.CriticalAttack));
            var target = World.SpawnMonster(1000, maxHp: 1000);
            World.Freeze<Mock<IDamageTransferService>>().Setup(t => t.TransferAsync(Monster, target, 400)).ReturnsAsync(300);

            var outcome = await World.Create<HitQueue>().EnqueueAsync(new HitRequest(Monster, target,
                new SkillInfo(SkillVnum: 1, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
                    Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0, TargetType: 0,
                    Element: 0, MpCost: 0, BCards: Array.Empty<BCardDto>()),
                IsPrimaryTarget: true, new TaskCompletionSource<HitOutcome>(), default));

            Assert.AreEqual(100, outcome.Damage);
            Assert.AreEqual(900, target.Hp);
        }
    }
}
