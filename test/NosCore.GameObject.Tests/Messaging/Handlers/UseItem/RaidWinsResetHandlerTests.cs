//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.RaidService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class RaidWinsResetHandlerTests
    {
        private const short TicketVNum = 5511;
        private const byte PerDay = 5;

        private static readonly ScriptedInstanceDefinition Raid = InstanceDefinitionBuilder.Named(16, "raid", "raid")
            .WithBoss(2034).LimitedToWinsPerDay(PerDay, resetBy: TicketVNum).Build();

        private TestWorld World;
        private ClientSession _session;
        private RaidWinService _wins;
        private InventoryItemInstance _ticket;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _wins = World.Create<RaidWinService>();
            World.Freeze<Mock<IScriptedInstanceService>>().Setup(s => s.GetRaidsByWinsResetItemAsync(TicketVNum))
                .ReturnsAsync(new List<ScriptedInstanceDefinition> { Raid });
            _ticket = _session.Character.Hold(new ItemInstance(new Item
            {
                VNum = TicketVNum, Type = NoscorePocketType.Main, ItemType = ItemType.Special, Effect = ItemEffectType.RaidWinsReset,
            }) { Amount = 1 }, NoscorePocketType.Main, 0);
        }

        [TestMethod]
        public async Task TheTicketGivesTodaysWinsBackAndIsUsedUp()
        {
            _wins.CountWin(_session.Character, Raid.Id, PerDay);

            await UseAsync();

            Assert.AreEqual(PerDay, _wins.WinsLeft(_session.Character, Raid.Id, PerDay));
            Assert.AreEqual(0, TicketsLeft());
        }

        [TestMethod]
        public async Task ATicketWithNothingToGiveBackIsKept()
        {
            await UseAsync();

            Assert.AreEqual(1, TicketsLeft());
        }

        private Task UseAsync() => new RaidWinsResetHandler(World.InventoryService,
            World.Freeze<Mock<IScriptedInstanceService>>().Object, _wins).HandleRoutedAsync(ItemUse.By(_session, _ticket));

        private int TicketsLeft() => _session.Character.Inventory.CountItem(TicketVNum);
    }
}
