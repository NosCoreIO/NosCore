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
using NosCore.Data.Enumerations;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Packets.ServerPackets.Miniland;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.MinilandService
{
    [TestClass]
    public class MinilandPacketsTests
    {
        private static readonly Dictionary<Guid, MapDesignObject> NothingInstalled = [];
        private TestWorld World;
        private ClientSession _session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
        }

        private InventoryItemInstance Hold(short slot, Item item, short durability = 0) =>
            World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(
                new ItemInstance(item) { Amount = 1, DurabilityPoint = durability }, _session.Character.CharacterId),
                NoscorePocketType.Miniland, slot).NotNull().Single();

        [TestMethod]
        public void AnObjectLeftInTheBagIsListedUnusedAtTheOrigin()
        {
            Hold(2, new Item { VNum = 3117, Type = NoscorePocketType.Miniland, Width = 2, Height = 3 }, 500);

            PacketAssert.AreEqual(new MlobjlstSubPacket
            {
                InUse = false,
                Slot = 2,
                MlObjSubPacket = new MlobjSubPacket
                {
                    MapX = 0, MapY = 0, Width = 2, Height = 3, DurabilityPoint = 0, Unknown = 100, IsSwitchedOn = false, IsInUse = false
                }
            }, _session.Character.GenerateMlobjlst(NothingInstalled).MlobjlstSubPacket.NotNull().Single().NotNull());
        }

        [TestMethod]
        public void APlacedObjectIsListedInUseWhereItStandsWithItsDurability()
        {
            var chest = Hold(0, new Item { VNum = 3120, Type = NoscorePocketType.Miniland, IsWarehouse = true }, 400);
            var installed = new Dictionary<Guid, MapDesignObject> { [chest.Id] = new() { MapX = 7, MapY = 4 } };

            PacketAssert.AreEqual(new MlobjlstSubPacket
            {
                InUse = true,
                Slot = 0,
                MlObjSubPacket = new MlobjSubPacket
                {
                    MapX = 7, MapY = 4, Width = 0, Height = 0, DurabilityPoint = 400, Unknown = 100, IsSwitchedOn = false, IsInUse = true
                }
            }, _session.Character.GenerateMlobjlst(installed).MlobjlstSubPacket.NotNull().Single().NotNull());
        }

        [TestMethod]
        public void AnObjectWithoutASizeIsPlacedOnOneCellAndKeepsTheMinilandWideValueOfTheList()
        {
            var chest = new MapDesignObject { MapX = 7, MapY = 4, Width = 0, Height = 0, Slot = 0 };

            PacketAssert.AreEqual(new MlobjPacket
            {
                InUse = true,
                Slot = 0,
                MlobjSubPacket = new MlobjSubPacket
                {
                    MapX = 7, MapY = 4, Width = 1, Height = 1, DurabilityPoint = 0, Unknown = 100, IsSwitchedOn = false, IsInUse = false
                }
            }, chest.GenerateMapDesignObject());
        }

        [TestMethod]
        public void ObjectsAreListedInSlotOrder()
        {
            Hold(5, new Item { VNum = 3117, Type = NoscorePocketType.Miniland });
            Hold(1, new Item { VNum = 3118, Type = NoscorePocketType.Miniland });

            CollectionAssert.AreEqual(new short[] { 1, 5 },
                _session.Character.GenerateMlobjlst(NothingInstalled).MlobjlstSubPacket.NotNull().Select(s => s.NotNull().Slot).ToArray());
        }
    }
}
