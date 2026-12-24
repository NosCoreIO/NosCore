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
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Battle
{
    [TestClass]
    public class ShellKillRecoveryHandlerTests
    {
        private const short DanderVnum = 24;

        private TestWorld World;
        private ClientSession _session;
        private MapInstance _map;
        private Mock<IEquipmentStatsService> _equipment;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _map = _session.Character.MapInstance;
            _map.LoadMonsters(
                new List<MapMonsterDto> { new() { MapMonsterId = 200, MapId = _map.Map.MapId, MapX = 1, MapY = 1, VNum = DanderVnum } },
                new NpcMonsterCatalog(new List<NpcMonsterDto>
                {
                    new() { NpcMonsterVNum = DanderVnum, MaxHp = 100, Level = 5, IsHostile = true },
                }));
            _map.LoadNpcs(
                new List<MapNpcDto> { new() { MapNpcId = 300, MapId = _map.Map.MapId, MapX = 2, MapY = 2, VNum = DanderVnum } },
                new NpcMonsterCatalog(new List<NpcMonsterDto>
                {
                    new() { NpcMonsterVNum = DanderVnum, MaxHp = 100, Level = 5 },
                }));
            _equipment = World.Freeze<Mock<IEquipmentStatsService>>();
            Wearing(default);
            _session.Character.MaxHp = 1000;
            _session.Character.Hp = 500;
            _session.Character.MaxMp = 800;
            _session.Character.Mp = 100;
            _session.Character.SpPoint = 0;
        }

        [TestMethod]
        public async Task AKillGivesBackWhatTheWeaponShellsName()
        {
            await new Spec("Killing a monster gives back the HP, MP and SP points of the weapon shells")
                .Given(TheWeaponShellsRecover_Hp_Mp_SpPoints, 200, 50, 30)
                .WhenAsync(TheCharacterKillsTheDander)
                .Then(TheCharacterShouldHave_Hp_Mp_SpPoints, 700, 150, 30)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRecoveryStopsAtTheMaximum()
        {
            await new Spec("The HP given back never goes past the character's maximum")
                .Given(TheWeaponShellsRecover_Hp_Mp_SpPoints, 900, 0, 0)
                .WhenAsync(TheCharacterKillsTheDander)
                .Then(TheCharacterShouldHave_Hp_Mp_SpPoints, 1000, 100, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACardThatStopsHpRecoveryLeavesTheMpAndSpPoints()
        {
            await new Spec("Under a no-HP-recovery card a kill still gives back MP and SP points")
                .Given(TheWeaponShellsRecover_Hp_Mp_SpPoints, 200, 50, 30)
                .And(TheCharacterCannotRecoverHp)
                .WhenAsync(TheCharacterKillsTheDander)
                .Then(TheCharacterShouldHave_Hp_Mp_SpPoints, 500, 150, 30)
                .ExecuteAsync();
        }

        private void TheCharacterCannotRecoverHp() => World.Freeze<Mock<IBuffService>>()
            .Setup(b => b.HasEffect(It.IsAny<IAliveEntity>(), BCardEffect.TimeCircleSkillsDisableHpRecovery)).Returns(true);

        [TestMethod]
        public async Task KillingAPlayerGivesNothingBack()
        {
            await new Spec("Only a monster's death gives the weapon shells' recovery")
                .Given(TheWeaponShellsRecover_Hp_Mp_SpPoints, 200, 50, 30)
                .WhenAsync(TheCharacterKillsAnotherPlayer)
                .Then(TheCharacterShouldHave_Hp_Mp_SpPoints, 500, 100, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task KillingAnNpcGivesNothingBack()
        {
            await new Spec("Killing an NPC or a pet gives no weapon shell recovery")
                .Given(TheWeaponShellsRecover_Hp_Mp_SpPoints, 200, 50, 30)
                .WhenAsync(TheCharacterKillsTheNpc)
                .Then(TheCharacterShouldHave_Hp_Mp_SpPoints, 500, 100, 0)
                .ExecuteAsync();
        }

        private void TheWeaponShellsRecover_Hp_Mp_SpPoints(int hp, int mp, int sp) => Wearing(new KillRecovery(hp, mp, sp));

        private Task TheCharacterKillsTheDander() =>
            World.Create<ShellKillRecoveryHandler>()
                .Handle(new EntityDiedEvent(_map.EnumerateMonsters().Single(), _session.Character));

        private Task TheCharacterKillsTheNpc() =>
            World.Create<ShellKillRecoveryHandler>()
                .Handle(new EntityDiedEvent(_map.EnumerateNpcs().Single(), _session.Character));

        private async Task TheCharacterKillsAnotherPlayer()
        {
            var victim = await World.CreateSessionAsync();
            await World.Create<ShellKillRecoveryHandler>()
                .Handle(new EntityDiedEvent(victim.Character, _session.Character));
        }

        private void TheCharacterShouldHave_Hp_Mp_SpPoints(int hp, int mp, int sp)
        {
            Assert.AreEqual(hp, _session.Character.Hp);
            Assert.AreEqual(mp, _session.Character.Mp);
            Assert.AreEqual(sp, _session.Character.SpPoint);
        }

        private void Wearing(KillRecovery recovery) =>
            _equipment.Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None with { KillRecovery = recovery });
    }
}
