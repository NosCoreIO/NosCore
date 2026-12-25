//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.InventoryService
{
    [TestClass]
    public class ItemUseServiceTests
    {
        [TestMethod]
        [DataRow(MapInstanceType.SheepFarmInstance)]
        [DataRow(MapInstanceType.DodgeMeteorInstance)]
        [DataRow(MapInstanceType.BushiKingDefenceInstance)]
        public async Task AMiniRaidRefusesEveryItem(MapInstanceType map)
        {
            var world = await TestWorld.CreateAsync();
            var session = await world.CreateSessionAsync();
            var events = world.Freeze<Mock<IGameEventDispatcher>>();
            session.Character.MapInstance = world.GetBaseMap(1);
            session.Character.MapInstance.MapInstanceType = map;
            var potion = session.Character.Hold(new ItemInstance(new Item
            {
                VNum = 1011, Type = NoscorePocketType.Main, ItemType = ItemType.Potion, Hp = 1500,
            }) { Amount = 1 }, NoscorePocketType.Main, 0);

            await world.Create<ItemUseService>().UseAsync(session, ItemUse.By(session, potion).Packet);

            events.Verify(e => e.RaiseAsync(It.IsAny<ItemUsedEvent>()), Times.Never);
            Assert.IsTrue(session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.CannotUseThisItemWhileTransformed));
        }

        [TestMethod]
        [DataRow(MapInstanceType.BaseMapInstance, false)]
        [DataRow(MapInstanceType.TalentArenaMapInstance, true)]
        public async Task AnArenaOfTalentsItemOnlyWorksInThatArena(MapInstanceType map, bool works)
        {
            var world = await TestWorld.CreateAsync();
            var session = await world.CreateSessionAsync();
            var events = world.Freeze<Mock<IGameEventDispatcher>>();
            session.Character.MapInstance = world.GetBaseMap(1);
            session.Character.MapInstance.MapInstanceType = map;
            var item = session.Character.Hold(new ItemInstance(new Item
            {
                VNum = 5936, Type = NoscorePocketType.Main, ItemType = ItemType.Special, OnlyInTalentArena = true,
            }) { Amount = 1 }, NoscorePocketType.Main, 0);

            await world.Create<ItemUseService>().UseAsync(session, ItemUse.By(session, item).Packet);

            events.Verify(e => e.RaiseAsync(It.IsAny<ItemUsedEvent>()), Times.Exactly(works ? 1 : 0));
            Assert.AreEqual(!works, session.LastPackets.OfType<SayiPacket>().Any(p => p.Message == Game18NConstString.CanNotBeUsedHere));
        }
    }
}
