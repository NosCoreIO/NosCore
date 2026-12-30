//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Ticks;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.ProductionService;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Production;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.ProductionService;

[TestClass]
public class CookingStationTests
{
    private TestWorld World;
    private ClientSession _session;
    private GameObject.Services.ProductionService.ProductionService _production;
    private NpcComponentBundle _npc;

    [TestInitialize]
    public async Task SetupAsync()
    {
        World = await TestWorld.CreateAsync();
        _session = await World.CreateSessionAsync();
        _session.Character.MapInstance = await World.CreateIdleMapAsync(1);
        _session.Character.MapInstanceId = _session.Character.MapInstance.MapInstanceId;
        _session.Character.PositionX = 5;
        _session.Character.PositionY = 7;
        var dishes = new List<RecipeDto>();
        var ingredients = new List<RecipeItemDto>();
        void Dish(short station, byte slot, short item, short amount, params (short VNum, short Amount)[] materials)
        {
            var id = (short)(dishes.Count + 1);
            dishes.Add(new RecipeDto { RecipeId = id, StationVNum = station, StationSlot = slot, ItemVNum = item, Amount = amount });
            foreach (var (vnum, count) in materials)
            {
                ingredients.Add(new RecipeItemDto { RecipeId = id, RecipeItemId = (short)(ingredients.Count + 1), ItemVNum = vnum, Amount = count });
            }
        }

        Dish(956, 1, 2288, 50, (2115, 3), (2295, 10));
        Dish(956, 2, 2289, 30, (2117, 3), (2295, 18));
        Dish(956, 0, 2290, 1, (2116, 3), (2294, 5));
        Dish(957, 2, 2293, 30, (2117, 5), (2118, 5), (2295, 22));
        Dish(959, 1, 2303, 50, (2294, 5), (2307, 1), (2308, 5));
        ingredients.Reverse();
        World.Inject(dishes);
        World.Inject(ingredients);
        foreach (var vnum in dishes.Select(d => d.ItemVNum).Union(ingredients.Select(i => i.ItemVNum)))
        {
            World.ItemList.Add(new ItemDto { VNum = vnum, Type = NoscorePocketType.Etc, ItemType = ItemType.Food });
        }

        _production = World.Create<GameObject.Services.ProductionService.ProductionService>();
    }

    private async Task OpenAsync(short vnum = 956)
    {
        World.Inject<IProductionService>(_production);
        _npc = _session.Character.MapInstance.PlaceNpc(new NpcMonsterDto { NpcMonsterVNum = vnum, MaxHp = 900, CookingDialog = 10023 }, 5, 7);
        _npc.World.AddComponent(_npc.Entity, new ExpiryComponent(World.Clock.GetCurrentInstant() + Duration.FromMinutes(3)));
        await World.Create<NpcRequestService>().RequestAsync(_session,
            new RequestNpcPacket { Type = VisualType.Npc, TargetId = _npc.VisualId });
    }

    private void GiveIngredients()
    {
        var items = World.GenerateItemProvider();
        _session.Character.Hold(items.Create(2115, 3), NoscorePocketType.Etc, 0);
        _session.Character.Hold(items.Create(2295, 10), NoscorePocketType.Etc, 1);
    }

    [TestMethod]
    public async Task TalkingOpensOnlyThisStationsDishesInMenuOrder()
    {
        await OpenAsync();

        var list = _session.LastPackets.OfType<MlistPacket>().Single();
        CollectionAssert.AreEqual(new short[] { 2290, 2288, 2289 }, list.ItemVNums);
        Assert.AreEqual(PdtsePacket.CookingMarker, list.EndOfList);
        Assert.AreEqual(WindowType.Production2, _session.LastPackets.OfType<WopenPacket>().Single().Type);
        foreach (var dish in list.ItemVNums)
        {
            await _production.ShowRecipeAsync(_session, dish);
        }

        var shown = _session.LastPackets.OfType<MlistMaterialsPacket>().ToList();
        CollectionAssert.AreEqual(new short[] { 1, 50, 30 }, shown.Select(r => r.Amount).ToList());
        Assert.IsTrue(shown.All(r => r.EndOfList == 0));
    }

    [TestMethod]
    public async Task AMapNpcOfTheSameKindKeepsItsOwnConversation()
    {
        var npc = _session.Character.MapInstance.PlaceNpc(new NpcMonsterDto { NpcMonsterVNum = 956, MaxHp = 900, CookingDialog = 10023 }, 5, 7);
        npc.Dialog = 100;
        World.Inject<IProductionService>(_production);

        await World.Create<NpcRequestService>().RequestAsync(_session,
            new RequestNpcPacket { Type = VisualType.Npc, TargetId = npc.VisualId });

        Assert.AreEqual(NpcDialogWindow.Conversation, _session.Character.NpcDialog?.Window);
        Assert.IsFalse(_session.LastPackets.OfType<MlistPacket>().Any());
    }

    [TestMethod]
    [DataRow(2288)]
    [DataRow(2115)]
    public async Task AnIncompleteRecipeCannotBeSelectedOrCooked(int missingItem)
    {
        GiveIngredients();
        World.ItemList.RemoveAll(i => i.VNum == missingItem);
        _production = World.Create<GameObject.Services.ProductionService.ProductionService>();
        await OpenAsync();

        await _production.ShowRecipeAsync(_session, 2288);
        await _production.CookAsync(_session, 2288, null);
        World.Clock.Advance(Duration.FromSeconds(3));
        await _production.CookAsync(_session, 2288, _npc.VisualId);

        CollectionAssert.AreEqual(new short[] { 2290, 2289 }, _session.LastPackets.OfType<MlistPacket>().Single().ItemVNums);
        Assert.IsFalse(_session.LastPackets.OfType<MlistMaterialsPacket>().Any());
        Assert.IsFalse(_session.LastPackets.OfType<DelayPacket>().Any());
        Assert.AreEqual(3, _session.Character.Inventory.CountItem(2115));
        Assert.AreEqual(10, _session.Character.Inventory.CountItem(2295));
        Assert.AreEqual(0, _session.Character.Inventory.CountItem(2288));
    }

    [TestMethod]
    public async Task CookingRequiresTheWholeBarAtTheOriginalStationAndConsumesOnce()
    {
        await OpenAsync();
        GiveIngredients();
        var id = _npc.VisualId;
        await _production.CookAsync(_session, 2288, null);
        var bar = _session.LastPackets.OfType<DelayPacket>().Single();
        Assert.AreEqual(DelayPacketType.Cooking, bar.Type);
        Assert.AreEqual(3000, bar.Delay);
        var finish = (PdtsePacket)bar.Packet.NotNull();
        Assert.AreEqual(id, finish.CookingStationId);
        Assert.AreEqual(2288, finish.VNum);
        await _production.CookAsync(_session, 2288, id);
        World.Clock.Advance(Duration.FromSeconds(3));
        await _production.CookAsync(_session, 2288, id + 1);
        await _production.CookAsync(_session, 2289, id);
        Assert.AreEqual(0, _session.Character.Inventory.CountItem(2288));
        Assert.AreEqual(3, _session.Character.Inventory.CountItem(2115));

        await _production.CookAsync(_session, finish.VNum, finish.CookingStationId);
        await _production.CookAsync(_session, finish.VNum, finish.CookingStationId);
        Assert.AreEqual(0, _session.Character.Inventory.CountItem(2115));
        Assert.AreEqual(0, _session.Character.Inventory.CountItem(2295));
        Assert.AreEqual(50, _session.Character.Inventory.CountItem(2288));
        Assert.AreEqual(50, _session.LastPackets.OfType<PdtiPacket>().Single().RecipeAmount);
    }

    [TestMethod]
    [DataRow(957, 2293, 30, 2117, 5, 2118, 5, 2295, 22)]
    [DataRow(959, 2303, 50, 2294, 5, 2307, 1, 2308, 5)]
    public async Task TheLargeCampfireAndIceMachineUseTheirOwnIngredients(int station, int dish, int amount,
        int first, int a, int second, int b, int third, int c)
    {
        await OpenAsync((short)station);
        var items = World.GenerateItemProvider();
        _session.Character.Hold(items.Create((short)first, (short)a), NoscorePocketType.Etc, 0);
        _session.Character.Hold(items.Create((short)second, (short)b), NoscorePocketType.Etc, 1);
        _session.Character.Hold(items.Create((short)third, (short)c), NoscorePocketType.Etc, 2);

        await _production.CookAsync(_session, (short)dish, null);
        World.Clock.Advance(Duration.FromSeconds(3));
        await _production.CookAsync(_session, (short)dish, _npc.VisualId);

        Assert.AreEqual(0, _session.Character.Inventory.CountItem((short)first));
        Assert.AreEqual(0, _session.Character.Inventory.CountItem((short)second));
        Assert.AreEqual(0, _session.Character.Inventory.CountItem((short)third));
        Assert.AreEqual(amount, _session.Character.Inventory.CountItem((short)dish));
        Assert.AreEqual((short)dish, _session.LastPackets.OfType<PdtiPacket>().Single().Vnum);
    }

    [TestMethod]
    public async Task AFullBagClosesTheWindowAndKeepsTheIngredients()
    {
        await OpenAsync();
        var items = World.GenerateItemProvider();
        var slots = World.InventoryService.GetMaxSlots(_session.Character, NoscorePocketType.Etc);
        for (short slot = 0; slot < slots; slot++)
        {
            _session.Character.Hold(items.Create(slot == 0 ? (short)2115 : (short)2295, 11), NoscorePocketType.Etc, slot);
        }

        await _production.CookAsync(_session, 2288, null);
        World.Clock.Advance(Duration.FromSeconds(3));
        await _production.CookAsync(_session, 2288, _npc.VisualId);
        Assert.AreEqual(Game18NConstString.FullInventory, _session.LastPackets.OfType<SayiPacket>().Single().Message);
        Assert.IsTrue(_session.LastPackets.OfType<ShopEndPacket>().Any());
        Assert.AreEqual(11, _session.Character.Inventory.CountItem(2115));
        Assert.AreEqual((slots - 1) * 11, _session.Character.Inventory.CountItem(2295));
        Assert.AreEqual(0, _session.Character.Inventory.CountItem(2288));
    }

    [TestMethod]
    public async Task ClosingTheWindowBreaksTheBar()
    {
        await OpenAsync();
        GiveIngredients();
        await _production.CookAsync(_session, 2288, null);
        _production.CloseCooking(_session);
        World.Clock.Advance(Duration.FromSeconds(3));
        await _production.CookAsync(_session, 2288, _npc.VisualId);

        Assert.IsNull(_session.Character.PendingDelayType);
        Assert.IsNull(_session.Character.NpcDialog);
        Assert.AreEqual(0, _session.Character.Inventory.CountItem(2288));
        Assert.AreEqual(3, _session.Character.Inventory.CountItem(2115));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task TheStationMustStillBeInReachAndInTimeBeforeTheNextMapTick(bool expired)
    {
        await OpenAsync();
        GiveIngredients();
        World.Clock.Advance(Duration.FromSeconds(expired ? 177 : 0));
        await _production.CookAsync(_session, 2288, null);
        if (!expired)
        {
            _session.Character.PositionX = 12;
        }

        World.Clock.Advance(Duration.FromSeconds(3));
        await _production.CookAsync(_session, 2288, _npc.VisualId);
        Assert.IsTrue(_session.LastPackets.OfType<ShopEndPacket>().Any());
        Assert.AreEqual(0, _session.Character.Inventory.CountItem(2288));
        Assert.AreEqual(3, _session.Character.Inventory.CountItem(2115));
    }

    [TestMethod]
    [DataRow(true, 0)]
    [DataRow(false, 0)]
    [DataRow(false, 700)]
    public async Task AWindowOutlivesTheStationButCannotMakeFood(bool startBeforeExpiry, int tickDelayMs)
    {
        await OpenAsync();
        GiveIngredients();
        var id = _npc.VisualId;
        World.Clock.Advance(Duration.FromSeconds(179));
        if (startBeforeExpiry)
        {
            await _production.CookAsync(_session, 2288, null);
        }

        World.Clock.Advance(Duration.FromMilliseconds(1000 + tickDelayMs));
        var map = _session.Character.MapInstance;
        var tick = new NpcExpiryTick();
        await tick.TickAsync(map, World.Clock.GetCurrentInstant());
        Assert.IsFalse(_npc.IsAlive);
        Assert.AreEqual(0, _npc.Hp);
        Assert.IsFalse(map.LastPackets.OfType<OutPacket>().Any());
        World.Clock.Advance(Duration.FromMilliseconds(599));
        await tick.TickAsync(map, World.Clock.GetCurrentInstant());
        Assert.IsFalse(map.LastPackets.OfType<OutPacket>().Any());
        World.Clock.Advance(Duration.FromMilliseconds(1));
        await tick.TickAsync(map, World.Clock.GetCurrentInstant());
        Assert.AreEqual(id, map.LastPackets.OfType<DiePacket>().Single().VisualId);
        Assert.AreEqual(id, map.LastPackets.OfType<OutPacket>().Single().VisualId);
        Assert.IsFalse(_session.LastPackets.OfType<ShopEndPacket>().Any());
        if (!startBeforeExpiry)
        {
            await _production.ShowRecipeAsync(_session, 2288);
            var preview = _session.LastPackets.OfType<MlistMaterialsPacket>().Single();
            Assert.AreEqual(50, preview.Amount);
            CollectionAssert.AreEqual(new[] { (2115, 3), (2295, 10) },
                preview.Materials.Select(m => ((int)m.VNum, (int)m.Amount)).ToArray());
            await _production.CookAsync(_session, 2288, null);
        }

        Assert.AreEqual(1, _session.LastPackets.OfType<DelayPacket>().Count());
        World.Clock.Advance(Duration.FromSeconds(3));
        await _production.CookAsync(_session, 2288, id);
        Assert.AreEqual(ShopEndPacketType.PersonalShop, _session.LastPackets.OfType<ShopEndPacket>().Single().Type);
        Assert.IsFalse(_session.LastPackets.OfType<SayiPacket>().Any());
        Assert.IsFalse(_session.LastPackets.OfType<PdtiPacket>().Any());
        Assert.AreEqual(0, _session.Character.Inventory.CountItem(2288));
        Assert.AreEqual(3, _session.Character.Inventory.CountItem(2115));
        Assert.AreEqual(10, _session.Character.Inventory.CountItem(2295));
    }

    [TestMethod]
    public async Task TheWrongStationCannotStartTheBarAndMissingIngredientsAreCheckedAtTheEnd()
    {
        await OpenAsync();
        await _production.CookAsync(_session, 2303, null);
        await _production.CookAsync(_session, 2288, null);
        Assert.AreEqual(1, _session.LastPackets.OfType<DelayPacket>().Count());
        Assert.IsFalse(_session.LastPackets.OfType<ShopEndPacket>().Any());
        World.Clock.Advance(Duration.FromSeconds(3));
        await _production.CookAsync(_session, 2288, _npc.VisualId);
        Assert.AreEqual(Game18NConstString.NotEnoughIngredients, _session.LastPackets.OfType<SayiPacket>().Single().Message);
        Assert.AreEqual(1, _session.LastPackets.OfType<ShopEndPacket>().Count());
        Assert.AreEqual(0, _session.Character.Inventory.CountItem(2288));
    }
}
