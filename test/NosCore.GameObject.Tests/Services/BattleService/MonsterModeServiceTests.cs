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
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class MonsterModeServiceTests
    {
        // A Holy Totem (2349) has its mode always active: card 4026 at 100%.
        private const short HolyTotemVnum = 2349;
        private const short TotemCard = 4026;

        private TestWorld World;
        private MapInstance _map;
        private Mock<IBuffService> _buffs;
        private MonsterModeService _service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _map = (await World.CreateSessionAsync()).Character.MapInstance;
            var catalog = World.Freeze<Mock<INpcCombatCatalog>>();
            catalog.Setup(c => c.GetModeBCards(HolyTotemVnum)).Returns(new[]
            {
                new BCardDto
                {
                    NpcMonsterVNum = HolyTotemVnum, Slot = BCardSlots.Mode,
                    Type = BCardEffect.BuffChanceCausing.Type(), SubType = BCardEffect.BuffChanceCausing.SubType(),
                    FirstData = 100, SecondData = TotemCard,
                },
            });
            _buffs = World.Freeze<Mock<IBuffService>>();
            _service = World.Create<MonsterModeService>();
        }

        [TestMethod]
        public async Task AnAlwaysActiveMonsterTakesItsModeCardOnceSpawned()
        {
            await new Spec("A Holy Totem takes its mode card as soon as it is on the map")
                .Given(AHolyTotem_IsOnTheMap, true)
                .WhenAsync(TheMapTicks)
                .Then(TheTotemShouldTakeItsModeCard)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonsterAlreadyCarryingItsModeCardIsLeftAsItIs()
        {
            await new Spec("A Holy Totem that already carries card 4026 is not given it again")
                .Given(AHolyTotem_IsOnTheMap, true)
                .And(TheTotemCarriesItsModeCard)
                .WhenAsync(TheMapTicks)
                .Then(NoCardShouldBeGiven)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonsterWhoseModeIsNotAlwaysActiveWaitsForItsThreshold()
        {
            await new Spec("A monster with the same cards but no always-active mode takes nothing at spawn")
                .Given(AHolyTotem_IsOnTheMap, false)
                .WhenAsync(TheMapTicks)
                .Then(NoCardShouldBeGiven)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADeadMonsterTakesNoModeCard()
        {
            await new Spec("A Holy Totem waiting to respawn takes nothing")
                .Given(AHolyTotem_IsOnTheMap, true)
                .And(TheTotemIsDead)
                .WhenAsync(TheMapTicks)
                .Then(NoCardShouldBeGiven)
                .ExecuteAsync();
        }

        private MonsterComponentBundle Totem => _map.EnumerateMonsters().Single();

        private void AHolyTotem_IsOnTheMap(bool alwaysActive) =>
            _map.LoadMonsters(
                new List<MapMonsterDto> { new() { MapMonsterId = 200, MapId = _map.Map.MapId, MapX = 1, MapY = 1, VNum = HolyTotemVnum } },
                new NpcMonsterCatalog(new List<NpcMonsterDto>
                {
                    new() { NpcMonsterVNum = HolyTotemVnum, MaxHp = 1000, Level = 50, AlwaysActive = alwaysActive },
                }));

        private void TheTotemCarriesItsModeCard() =>
            _buffs.Setup(b => b.HasBuff(It.Is<IAliveEntity>(e => e.VisualId == Totem.VisualId), TotemCard)).Returns(true);

        private void TheTotemIsDead()
        {
            var totem = Totem;
            totem.Hp = 0;
            totem.IsAlive = false;
        }

        private Task TheMapTicks() => _service.TickAsync(_map);

        private void TheTotemShouldTakeItsModeCard() =>
            _buffs.Verify(b => b.InflictCardsAsync(It.Is<IAliveEntity>(e => e.VisualId == Totem.VisualId),
                It.Is<IAliveEntity>(e => e.VisualId == Totem.VisualId),
                It.Is<IReadOnlyList<BCardDto>>(cards => cards.Single().SecondData == TotemCard)), Times.Once);

        private void NoCardShouldBeGiven() =>
            _buffs.Verify(b => b.InflictCardsAsync(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(),
                It.IsAny<IReadOnlyList<BCardDto>>()), Times.Never);
    }
}
