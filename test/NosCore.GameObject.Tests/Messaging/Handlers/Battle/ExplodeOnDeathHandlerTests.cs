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
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Battle
{
    [TestClass]
    public class ExplodeOnDeathHandlerTests
    {
        private const short LanetanVnum = 154;
        private const byte LanetanLevel = 55;

        private MapInstance _map;
        private readonly Mock<INpcCombatCatalog> _catalog = new();
        private readonly Mock<IExplosionService> _explosions = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            var world = await TestWorld.CreateAsync();
            _map = world.GetBaseMap(0);
            _map.LoadMonsters(
                new List<MapMonsterDto> { new() { MapMonsterId = 200, MapId = 0, MapX = 4, MapY = 2, VNum = LanetanVnum } },
                new NpcMonsterCatalog(new List<NpcMonsterDto> { new() { NpcMonsterVNum = LanetanVnum, MaxHp = 100, Level = LanetanLevel } }));
        }

        [TestMethod]
        public async Task AMonsterWithADeathExplosionTakesItsLevelInDamageToThoseAroundIt()
        {
            DeathCards(Card(BCardEffect.SpecialDamageAndExplosionsExplosionCauses));
            var exploded = new TaskCompletionSource();
            _explosions.Setup(b => b.ExplodeAfterDeathAsync(It.IsAny<MonsterComponentBundle>(), It.IsAny<int>(), It.IsAny<int>()))
                .Callback(exploded.SetResult).Returns(Task.CompletedTask);

            await DieAsync();

            await exploded.Task.WaitAsync(TimeSpan.FromSeconds(5));
            _explosions.Verify(b => b.ExplodeAfterDeathAsync(It.Is<MonsterComponentBundle>(e => e.VisualId == Lanetan().VisualId), 4, 10 * LanetanLevel), Times.Once);
        }

        [TestMethod]
        public async Task ADeathWithoutAnExplosionHurtsNobody()
        {
            DeathCards(Card(BCardEffect.SpecialEffectsDecreaseKillerHp));

            await DieAsync();

            _explosions.VerifyNoOtherCalls();
        }

        private MonsterComponentBundle Lanetan() => _map.EnumerateMonsters().Single();

        private Task DieAsync() =>
            new ExplodeOnDeathHandler(_catalog.Object, _explosions.Object).Handle(new EntityDiedEvent(Lanetan(), null));

        private void DeathCards(params BCardDto[] cards) => _catalog.Setup(c => c.GetDeathBCards(LanetanVnum)).Returns(cards);

        private static BCardDto Card(BCardEffect effect) => new()
        {
            Type = effect.Type(),
            SubType = effect.SubType(),
            FirstData = 4,
            SecondData = 10,
            IsSecondLevelScaled = true,
            Slot = 2,
        };
    }
}
