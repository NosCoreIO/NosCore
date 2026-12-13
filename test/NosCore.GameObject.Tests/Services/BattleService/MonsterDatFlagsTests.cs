//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class MonsterDatFlagsTests
    {
        private TestWorld World;
        private ClientSession Attacker;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Attacker = await World.CreateSessionAsync();
            Attacker.Character.PositionX = 2;
            Attacker.Character.PositionY = 5;
            World.Freeze<Mock<IDamageCalculator>>()
                .Setup(c => c.Calculate(It.IsAny<CombatStats>(), It.IsAny<CombatStats>(), It.IsAny<SkillInfo>()))
                .Returns(new DamageResult(1, SuPacketHitMode.SuccessAttack));
            World.Freeze<Mock<IBuffService>>()
                .Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>()))
                .Returns(Array.Empty<BuffInstance>());
            World.Freeze<Mock<INpcCombatCatalog>>()
                .Setup(c => c.GetNpcBCards(It.IsAny<short>()))
                .Returns(Array.Empty<BCardDto>());
            World.Freeze<Mock<IEquipmentStatsService>>()
                .Setup(e => e.Resolve(It.IsAny<IAliveEntity>()))
                .Returns(EquipmentStats.None);
            World.UseReal<IBattleStatsProvider, BattleStatsProvider>();
        }

        private async Task PushAsync(IAliveEntity target)
        {
            await World.Create<HitQueue>().EnqueueAsync(new HitRequest(
                Origin: Attacker.Character,
                Target: target,
                Skill: new SkillInfo(1, 1, 0, 0, 0, 0, 0, TargetHitType.SingleTargetHit, 0, 0, 0, 0, 0, 0,
                    new[]
                    {
                        new BCardDto
                        {
                            Type = BCardEffect.SpecialActionsPushBack.Type(),
                            SubType = BCardEffect.SpecialActionsPushBack.SubType(),
                            FirstData = 2,
                        },
                    }),
                IsPrimaryTarget: true,
                Completion: new TaskCompletionSource<HitOutcome>(TaskCreationOptions.RunContinuationsAsynchronously),
                Cancellation: CancellationToken.None));
        }

        [TestMethod]
        public async Task AMonsterThatCannotBeMovedStaysWhereItIsWhenPushed()
        {
            var monster = World.GetBaseMap(TestWorld.TestMapId)
                .SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 1619, MaxHp = 1_000_000, CantBeMoved = true }, 3, 5, false);

            await PushAsync(monster);

            Assert.AreEqual(3, monster.PositionX);
        }

        [TestMethod]
        public async Task AnOrdinaryMonsterIsPushed()
        {
            var monster = World.GetBaseMap(TestWorld.TestMapId)
                .SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 1_000_000 }, 3, 5, false);

            await PushAsync(monster);

            Assert.AreEqual(5, monster.PositionX);
        }

        [TestMethod]
        public void AMonstersStatInfoCarriesItsChampionLevel()
        {
            var monster = World.GetBaseMap(TestWorld.TestMapId)
                .SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 1619, Level = 98, HeroLevel = 100, MaxHp = 100 }, 3, 5, false);

            var st = monster.GenerateStatInfo();

            Assert.AreEqual(98, st.Level);
            Assert.AreEqual(100, st.HeroLvl);
        }
    }
}
