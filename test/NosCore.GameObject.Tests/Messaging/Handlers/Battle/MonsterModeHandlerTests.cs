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
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.SpeedCalculationService;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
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

        // monster.dat: a Wiggler (228) switches to look 482 below 50% HP.
        private const short WigglerVnum = 228;
        private const short WigglerLook = 482;

        // monster.dat: a Ginseng (284) has its mode always on, with look 540 and a Movement impossible card;
        // a Zombie Guard (296) has its mode always on with its own look 295.
        private const short BossVnum = 284;
        private const short BossLook = 540;
        private const short ZombieGuardVnum = 296;
        private const short ZombieGuardLook = 295;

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
                new List<MapMonsterDto>
                {
                    new() { MapMonsterId = 200, MapId = _map.Map.MapId, MapX = 1, MapY = 1, VNum = MokanWarriorVnum },
                    new() { MapMonsterId = 201, MapId = _map.Map.MapId, MapX = 2, MapY = 2, VNum = WigglerVnum },
                    new() { MapMonsterId = 202, MapId = _map.Map.MapId, MapX = 3, MapY = 3, VNum = BossVnum },
                    new() { MapMonsterId = 203, MapId = _map.Map.MapId, MapX = 4, MapY = 4, VNum = ZombieGuardVnum },
                },
                new NpcMonsterCatalog(new List<NpcMonsterDto>
                {
                    new() { NpcMonsterVNum = MokanWarriorVnum, MaxHp = 1000, Level = 30, IsHostile = true, HpThreshold = 40 },
                    new() { NpcMonsterVNum = WigglerVnum, MaxHp = 1000, Level = 20, IsHostile = true, HpThreshold = 50, CModeVNum = WigglerLook, Speed = 3, IconId = 226 },
                    new() { NpcMonsterVNum = BossVnum, MaxHp = 1000, Level = 50, IsHostile = true, AlwaysActive = true, CModeVNum = BossLook, Speed = 4, IconId = BossVnum },
                    new() { NpcMonsterVNum = ZombieGuardVnum, MaxHp = 1000, Level = 40, IsHostile = true, AlwaysActive = true, CModeVNum = ZombieGuardLook, Speed = 12, IconId = ZombieGuardLook },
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
            catalog.Setup(c => c.GetModeBCards(WigglerVnum)).Returns(new[]
            {
                new BCardDto
                {
                    NpcMonsterVNum = WigglerVnum, Slot = BCardSlots.Mode,
                    Type = BCardEffect.MoveMovementSpeedIncreased.Type(), SubType = BCardEffect.MoveMovementSpeedIncreased.SubType(),
                    FirstData = 7,
                },
            });
            catalog.Setup(c => c.GetModeBCards(BossVnum)).Returns(new[]
            {
                new BCardDto
                {
                    NpcMonsterVNum = BossVnum, Slot = BCardSlots.Mode,
                    Type = BCardEffect.MoveMovementImpossible.Type(), SubType = BCardEffect.MoveMovementImpossible.SubType(),
                },
            });
            _buffs = World.Freeze<Mock<IBuffService>>();
            _buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns([]);
            World.Inject<ISpeedCalculationService>(World.Create<SpeedCalculationService>());
            World.UseReal<IMonsterModeService, MonsterModeService>();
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

        [TestMethod]
        public async Task AWigglerBelowHalfHpSwitchesToItsLook()
        {
            await new Spec("A Wiggler hit from 60% to 40% HP shows its look 482")
                .WhenAsync(TheWigglerIsHitFrom_To_, 600, 400)
                .Then(TheMapShouldSeeTheWigglerLook_, (int)WigglerLook)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWigglerAboveHalfHpKeepsItsLook()
        {
            await new Spec("A Wiggler hit from 90% to 60% HP shows no look")
                .WhenAsync(TheWigglerIsHitFrom_To_, 900, 600)
                .Then(TheMapShouldSeeNoLookChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWigglerKilledInItsLookDropsIt()
        {
            await new Spec("A Wiggler killed after switching to its look drops it")
                .GivenAsync(TheWigglerIsHitFrom_To_, 600, 400)
                .WhenAsync(TheWigglerIsKilledFrom_, 400)
                .Then(TheMapShouldSeeTheWigglerLook_, -1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWigglerKilledInOneBlowFromFullHpShowsNoLook()
        {
            await new Spec("A Wiggler killed outright from full HP never had its look")
                .WhenAsync(TheWigglerIsKilledFrom_, 1000)
                .Then(TheMapShouldSeeNoLookChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerArrivingAfterTheSwitchSeesTheLook()
        {
            await new Spec("A Wiggler already in its look is shown in it to whoever arrives")
                .GivenAsync(TheWigglerIsHitFrom_To_, 600, 400)
                .Then(TheWigglerShouldBeShownWithLook_, (short?)WigglerLook)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARespawnedWigglerIsShownWithItsOwnLook()
        {
            await new Spec("A Wiggler killed in its look comes back in its own")
                .GivenAsync(TheWigglerIsHitFrom_To_, 600, 400)
                .AndAsync(TheWigglerIsKilledFrom_, 400)
                .When(TheWigglerRespawns)
                .Then(TheWigglerShouldBeShownWithLook_, (short?)null)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWigglerInItsLookRunsFasterUntilItDies()
        {
            await new Spec("A Wiggler's mode card adds 7 to its speed of 3 while it is in its look")
                .GivenAsync(TheWigglerIsHitFrom_To_, 600, 400)
                .Then(TheWigglerSpeedShouldBe_, 10)
                .WhenAsync(TheWigglerIsKilledFrom_, 400)
                .Then(TheWigglerSpeedShouldBe_, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public void AMonsterWhoseModeIsAlwaysOnAppearsInItsLook() =>
            Assert.AreEqual((short?)BossLook, Boss.GenerateIn().InNonPlayerSubPacket?.Morph);

        [TestMethod]
        public void AMonsterWhoseModeLookIsItsOwnAppearsAsUsual() =>
            Assert.IsNull(_map.EnumerateMonsters().Single(m => m.NpcMonster.NpcMonsterVNum == ZombieGuardVnum)
                .GenerateIn().InNonPlayerSubPacket?.Morph);

        [TestMethod]
        public void AMonsterInALookWithAMovementImpossibleCardStandsStill() =>
            Assert.AreEqual(0, World.Create<SpeedCalculationService>().CalculateSpeed(Boss));

        private MonsterComponentBundle Boss => _map.EnumerateMonsters().Single(m => m.NpcMonster.NpcMonsterVNum == BossVnum);

        private void TheWigglerSpeedShouldBe_(int speed) => Assert.AreEqual(speed, (int)Wiggler.Speed);

        private void TheWigglerRespawns() => Wiggler.Respawn((Wiggler.FirstX, Wiggler.FirstY));

        private void TheWigglerShouldBeShownWithLook_(short? look) =>
            Assert.AreEqual(look, Wiggler.GenerateIn().InNonPlayerSubPacket?.Morph);

        private MonsterComponentBundle Monster => _map.EnumerateMonsters().Single(m => m.NpcMonster.NpcMonsterVNum == MokanWarriorVnum);

        private MonsterComponentBundle Wiggler => _map.EnumerateMonsters().Single(m => m.NpcMonster.NpcMonsterVNum == WigglerVnum);

        private Task TheWigglerIsHitFrom_To_(int before, int after)
        {
            var wiggler = Wiggler;
            wiggler.Hp = after;
            _map.LastPackets.Clear();
            return _handler.Handle(new EntityDamagedEvent(_session.Character, wiggler, before - after, false, after, before));
        }

        private Task TheWigglerIsKilledFrom_(int before)
        {
            var wiggler = Wiggler;
            _map.LastPackets.Clear();
            return _handler.Handle(new EntityDamagedEvent(_session.Character, wiggler, before, true, 0, before));
        }

        private void TheMapShouldSeeTheWigglerLook_(int look)
        {
            var packet = _map.LastPackets.OfType<CModePacket>().Single();
            Assert.AreEqual(VisualType.Monster, packet.VisualType);
            Assert.AreEqual(Wiggler.VisualId, packet.VisualId);
            Assert.AreEqual(look, packet.Morph);
        }

        private void TheMapShouldSeeNoLookChange() => Assert.IsFalse(_map.LastPackets.OfType<CModePacket>().Any());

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
