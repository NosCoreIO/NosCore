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
    public class ModeCallOnDeathHandlerTests
    {
        private const short GinsengPotVnum = 291;
        private const short GinsengVnum = 284;

        private MapInstance _map;
        private readonly Mock<INpcCombatCatalog> _catalog = new();
        private readonly Mock<IMonsterModeService> _modes = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            var world = await TestWorld.CreateAsync();
            _map = world.GetBaseMap(0);
            _map.LoadMonsters(
                new List<MapMonsterDto> { new() { MapMonsterId = 200, MapId = 0, MapX = 4, MapY = 2, VNum = GinsengPotVnum } },
                new NpcMonsterCatalog(new List<NpcMonsterDto> { new() { NpcMonsterVNum = GinsengPotVnum, MaxHp = 100, Level = 50 } }));
        }

        [TestMethod]
        public async Task AFallenPotCallsTheKindItsDeathCardNames()
        {
            DeathCard(BCardEffect.ModeOccuringChance);
            var called = new TaskCompletionSource();
            _modes.Setup(m => m.CallAfterDeathAsync(It.IsAny<MonsterComponentBundle>(), It.IsAny<short>()))
                .Callback(called.SetResult).Returns(Task.CompletedTask);

            await DieAsync();

            await called.Task.WaitAsync(TimeSpan.FromSeconds(5));
            _modes.Verify(m => m.CallAfterDeathAsync(It.Is<MonsterComponentBundle>(e => e.VisualId == Pot().VisualId), GinsengVnum), Times.Once);
        }

        [TestMethod]
        public async Task ADeathWithoutTheCardCallsNobody()
        {
            DeathCard(BCardEffect.SpecialEffectsDecreaseKillerHp);

            await DieAsync();

            _modes.VerifyNoOtherCalls();
        }

        private MonsterComponentBundle Pot() => _map.EnumerateMonsters().Single();

        private Task DieAsync() => new ModeCallOnDeathHandler(_catalog.Object, _modes.Object).Handle(new EntityDiedEvent(Pot(), null));

        private void DeathCard(BCardEffect effect) => _catalog.Setup(c => c.GetDeathBCards(GinsengPotVnum)).Returns(
        [
            new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = 100, SecondData = GinsengVnum, Slot = 2 },
        ]);
    }
}
