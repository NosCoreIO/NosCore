//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Guri;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Tests.Shared;
using ClientGuriPacket = NosCore.Packets.ClientPackets.UI.GuriPacket;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Guri
{
    [TestClass]
    public class TitleHandlerTests
    {
        private const short TitleVNum = 9349;

        private TestWorld World;
        private ClientSession _session;
        private ClientSession _bystander;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _bystander = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(1);
            _bystander.Character.MapInstance = World.GetBaseMap(1);
        }

        [TestMethod]
        public async Task ConfirmingAddsTheTitleAndUsesUpTheItemAsync()
        {
            HoldingTheTitle();

            await ConfirmingAsync();

            Assert.AreEqual(TitleVNum, _session.Character.Titles.Single().TitleType);
            Assert.AreEqual(0, _session.Character.InventoryService.CountItem(TitleVNum));
            Assert.AreEqual(1, _session.LastPackets.OfType<TitlePacket>().Count());
        }

        [TestMethod]
        public async Task OnlyTheOwnerReceivesItsTitleListAsync()
        {
            HoldingTheTitle();
            _bystander.LastPackets.Clear();

            await ConfirmingAsync();

            Assert.IsFalse(_bystander.LastPackets.OfType<TitlePacket>().Any());
        }

        private void HoldingTheTitle()
        {
            var item = new Item { VNum = TitleVNum, Type = NoscorePocketType.Main, ItemType = ItemType.Title };
            var title = InventoryItemInstance.Create(new ItemInstanceForTest(TitleVNum) { Amount = 1, Item = item },
                _session.Character.CharacterId);
            title.Slot = 0;
            title.Type = NoscorePocketType.Main;
            _session.Character.InventoryService[title.ItemInstanceId] = title;
        }

        private Task ConfirmingAsync() =>
            World.Create<TitleHandler>().Handle(new GuriPacketReceivedEvent(_session, new ClientGuriPacket
            {
                Type = GuriPacketType.Title,
                Argument = TitleVNum,
                VisualId = 0
            }));

        private sealed class ItemInstanceForTest(short vnum) : NosCore.Data.Dto.ItemInstanceDto, IItemInstance
        {
            public new Guid Id { get; set; } = Guid.NewGuid();
            public new short ItemVNum { get; set; } = vnum;
            public Item Item { get; set; } = new() { VNum = vnum, Type = NoscorePocketType.Main };
            public object Clone() => MemberwiseClone();
        }
    }
}
