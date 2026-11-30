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
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Battle
{
    [TestClass]
    public class MonsterModeHandlerTests
    {
        // monster.dat: a Mokan Warrior (559) takes card 211 (defence up) when its HP falls below 40%.
        private const short MokanWarriorVnum = 559;
        private const short DefenceCard = 211;

        private TestWorld World;
        private ClientSession _session;
        private MapInstance _map;
        private Mock<IBuffService> _buffs;
        private MonsterModeHandler _handler;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _map = _session.Character.MapInstance;
            _map.LoadMonsters(
                new List<MapMonsterDto> { new() { MapMonsterId = 200, MapId = _map.Map.MapId, MapX = 1, MapY = 1, VNum = MokanWarriorVnum } },
                new NpcMonsterCatalog(new List<NpcMonsterDto>
                {
                    new() { NpcMonsterVNum = MokanWarriorVnum, MaxHp = 1000, Level = 30, IsHostile = true, HpThreshold = 40 },
                }));
            var catalog = World.Freeze<Mock<INpcCombatCatalog>>();
            catalog.Setup(c => c.GetModeBCards(MokanWarriorVnum)).Returns(new[]
            {
                new BCardDto
                {
                    NpcMonsterVNum = MokanWarriorVnum, Slot = BCardSlots.Mode,
                    Type = BCardEffect.BuffChanceCausing.Type(), SubType = BCardEffect.BuffChanceCausing.SubType(),
                    FirstData = 80, SecondData = DefenceCard,
                },
            });
            _buffs = World.Freeze<Mock<IBuffService>>();
            _handler = World.Create<MonsterModeHandler>();
        }

        [TestMethod]
        public async Task AHitThatTakesTheMonsterBelowItsThresholdEngagesItsMode()
        {
            await new Spec("A Mokan Warrior hit from 50% to 30% HP takes its defence card")
                .WhenAsync(TheMonsterIsHitFrom_To_, 500, 300)
                .Then(TheMonsterShouldTakeItsModeCard)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHitAboveTheThresholdLeavesTheMonsterAsItIs()
        {
            await new Spec("A hit that leaves the monster above 40% engages nothing")
                .WhenAsync(TheMonsterIsHitFrom_To_, 900, 500)
                .Then(TheMonsterShouldTakeNoCard)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonsterAlreadyBelowItsThresholdIsNotEngagedAgain()
        {
            await new Spec("Each further hit below 40% engages nothing more")
                .WhenAsync(TheMonsterIsHitFrom_To_, 300, 200)
                .Then(TheMonsterShouldTakeNoCard)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AShieldedBlowThatStartsBelowTheThresholdEngagesNothing()
        {
            await new Spec("A 300 blow on a monster at 30%, mostly absorbed, does not count as crossing 40%")
                .WhenAsync(TheMonsterTakes_FromHp_To_, 300, 300, 200)
                .Then(TheMonsterShouldTakeNoCard)
                .ExecuteAsync();
        }

        private MonsterComponentBundle Monster => _map.EnumerateMonsters().Single();

        private Task TheMonsterIsHitFrom_To_(int before, int after)
        {
            var monster = Monster;
            monster.Hp = after;
            return _handler.Handle(new EntityDamagedEvent(_session.Character, monster, before - after, false, after, before));
        }

        private Task TheMonsterTakes_FromHp_To_(int damage, int before, int after)
        {
            var monster = Monster;
            monster.Hp = after;
            return _handler.Handle(new EntityDamagedEvent(_session.Character, monster, damage, false, after, before));
        }

        private void TheMonsterShouldTakeItsModeCard() =>
            _buffs.Verify(b => b.InflictCardsAsync(It.Is<IAliveEntity>(e => e.VisualId == Monster.VisualId),
                It.IsAny<IAliveEntity>(), It.Is<IReadOnlyList<BCardDto>>(cards => cards.Single().SecondData == DefenceCard)), Times.Once);

        private void TheMonsterShouldTakeNoCard() =>
            _buffs.Verify(b => b.InflictCardsAsync(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(),
                It.IsAny<IReadOnlyList<BCardDto>>()), Times.Never);
    }
}
