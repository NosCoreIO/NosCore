//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class MateOwnCardsTests
    {
        private static BCardDto Card(byte slot) => new()
        {
            Type = BCardEffect.DamageTakenChanceAllDecreased.Type(),
            SubType = BCardEffect.DamageTakenChanceAllDecreased.SubType(),
            FirstData = 45,
            SecondData = 80,
            Slot = slot,
        };

        [TestMethod]
        public async Task APetHoldsTheCardsThatAreAlwaysOnForItsKind()
        {
            var always = Card(0);
            var catalog = new Mock<INpcCombatCatalog>();
            catalog.Setup(c => c.GetNpcBCards(333)).Returns([always, Card(1)]);
            var map = (await TestWorld.CreateAsync()).GetBaseMap(TestWorld.TestMapId);
            var pet = TestMates.Pet(1, vnum: 333);
            var entity = new MateComponentBundle(map.EcsWorld.CreateMate((int)pet.MateTransportId, pet, map, 0, 0, 2), map.EcsWorld);

            var lines = Effects.Lasting(Mock.Of<IEquipmentStatsService>(), npcCombatCatalog: catalog.Object).Of(entity).Lines;

            Assert.AreSame(always, lines.Single());
        }
    }
}
