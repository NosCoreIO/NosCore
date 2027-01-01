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
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ProductionService;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem;

[TestClass]
public class CookingStationHandlerTests
{
    private const short SmallCampfireWood = 1375;
    private const short SmallCampfire = 956;

    private TestWorld World;
    private ClientSession _session;
    private MapInstance _map;
    private InventoryItemInstance _item;
    private CookingStationHandler _handler;

    [TestInitialize]
    public async Task SetupAsync()
    {
        World = await TestWorld.CreateAsync();
        World.Inject(new List<NpcMonsterDto>
        {
            new() { NpcMonsterVNum = SmallCampfire, MaxHp = 907, CookingDialog = 10023, EffectIdConstantly = 3015 },
            new() { NpcMonsterVNum = 957, MaxHp = 907, CookingDialog = 10024, EffectIdConstantly = 3015 },
            new() { NpcMonsterVNum = 959, MaxHp = 907, CookingDialog = 10026 },
            new() { NpcMonsterVNum = 960, MaxHp = 907, CookingDialog = 10027 },
            new() { NpcMonsterVNum = 961, MaxHp = 907 }
        });
        World.Freeze<Mock<IProductionService>>().Setup(s => s.HasDishes(It.IsAny<short>())).Returns((short vnum) => vnum != 960);
        _handler = World.Create<CookingStationHandler>();
        _session = await World.CreateSessionAsync();
        _map = World.GetBaseMap(1);
        Assert.IsTrue(MapChangeService.MovePlayer(_session, World.GetBaseMap(TestWorld.TestMapId), _map, 5, 7));
        _item = _session.Character.Hold(new KitInstance { Amount = 2 }, NoscorePocketType.Main, 0);
    }

    [TestMethod]
    [DataRow(1375, 956, 10023, 3015)]
    [DataRow(1376, 957, 10024, 3015)]
    [DataRow(1437, 959, 10026, 0)]
    public async Task UsingAKitPlacesItsStationUntilItsHpRunsOut(int kit, int vnum, int dialog, int effect)
    {
        _item.ItemInstance.Item.VNum = (short)kit;
        _item.ItemInstance.Item.EffectValue = (short)vnum;
        await UseAsync();

        var station = _map.EnumerateNpcs().Single();
        Assert.AreEqual((short)vnum, station.NpcMonster?.NpcMonsterVNum);
        Assert.AreEqual((short)5, station.PositionX);
        Assert.AreEqual((short)7, station.PositionY);
        Assert.AreEqual(World.Clock.GetCurrentInstant() + Duration.FromMilliseconds(181400),
            station.World.TryGetComponent<ExpiryComponent>(station.Entity)?.ExpiresAt);
        Assert.AreEqual((short)1, _item.ItemInstance.Amount);
        Assert.IsTrue(_session.LastPackets.OfType<IvnPacket>().Any());
        var shown = _map.LastPackets.OfType<InPacket>().Single();
        Assert.AreEqual(VisualType.Npc, shown.VisualType);
        Assert.AreEqual(vnum.ToString(), shown.VNum);
        Assert.AreEqual(station.VisualId, shown.VisualId);
        Assert.AreEqual((short)dialog, shown.InNonPlayerSubPacket?.Dialog);
        Assert.AreEqual((byte)2, shown.Direction);
        Assert.AreEqual((short)effect, station.Effect);
        Assert.AreEqual((short)5000, station.EffectDelay);
    }

    [TestMethod]
    public async Task TheLastKitIsUsedUp()
    {
        _item.ItemInstance.Amount = 1;

        await UseAsync();

        Assert.AreEqual(1, _map.EnumerateNpcs().Count());
        Assert.IsNull(_session.Character.Inventory.LoadBySlotAndType(_item.Slot, _item.Type));
    }

    [TestMethod]
    [DataRow(9999)]
    [DataRow(960)]
    [DataRow(961)]
    public async Task AKitWithoutAnNpcDialogOrDishesIsKept(int vnum)
    {
        _item.ItemInstance.Item.EffectValue = vnum;

        await UseAsync();

        Assert.IsFalse(_map.EnumerateNpcs().Any());
        Assert.AreEqual((short)2, _item.ItemInstance.Amount);
    }

    [TestMethod]
    public async Task AnotherEffectIsIgnored()
    {
        _item.ItemInstance.Item.Effect = ItemEffectType.Teleport;

        await UseAsync();

        Assert.IsFalse(_map.EnumerateNpcs().Any());
        Assert.AreEqual((short)2, _item.ItemInstance.Amount);
    }

    private Task UseAsync() => _handler.HandleRoutedAsync(new ItemUsedEvent(_session, _item,
        new UseItemPacket { Type = PocketType.Main, Slot = 0 }));

    private sealed class KitInstance : NosCore.Data.Dto.ItemInstanceDto, IItemInstance
    {
        public new Guid Id { get; set; } = Guid.NewGuid();
        public new short ItemVNum { get; set; } = SmallCampfireWood;
        public Item Item { get; set; } = new()
        {
            VNum = SmallCampfireWood, Type = NoscorePocketType.Main, ItemType = ItemType.Special,
            Effect = ItemEffectType.CookingStation, EffectValue = SmallCampfire
        };
        public object Clone() => MemberwiseClone();
    }
}
