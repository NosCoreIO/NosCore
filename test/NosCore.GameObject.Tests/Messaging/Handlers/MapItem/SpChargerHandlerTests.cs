//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.MapItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ClientPackets.Drops;
using NosCore.Packets.ServerPackets.Specialists;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.MapItem
{
    [TestClass]
    public class SpChargerHandlerTests
    {
        private TestWorld World;
        private ClientSession _session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
        }

        [TestMethod]
        [DataRow(ItemEffectType.SpCharger, 500)]
        [DataRow(ItemEffectType.Gold, 0)]
        public async Task AChargerOnTheGroundGivesItsPointsOnce(ItemEffectType effect, int points)
        {
            _session.Character.SpPoint = 1000;
            var charger = new ItemInstance(new Item { VNum = 1, Type = NoscorePocketType.Main, ItemType = ItemType.Map, Effect = effect, EffectValue = 500 }) { Amount = 1 };
            var onTheGround = World.MapItemProvider.NotNull().Create(_session.Character.MapInstance, charger,
                _session.Character.PositionX, _session.Character.PositionY);
            var pickUp = new MapItemPickedUpEvent(_session, onTheGround.VisualId, 1, 1, onTheGround.ItemInstance,
                new GetPacket { PickerType = VisualType.Player, VisualId = onTheGround.VisualId });
            var handler = World.Create<SpChargerHandler>();

            await handler.Handle(pickUp);
            await handler.Handle(pickUp);

            Assert.AreEqual(1000 + points, _session.Character.SpPoint);
            Assert.AreEqual(points > 0 ? 1 : 0, _session.LastPackets.OfType<SpPacket>().Count());
        }
    }
}
