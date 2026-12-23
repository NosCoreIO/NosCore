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
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.HiddenTimeSpaceService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.TimeSpaces;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.HiddenTimeSpaceService;

[TestClass]
public class HiddenTimeSpaceServiceTests
{
    private const short Rod = 2155;
    private const short ShiningRod = 2457;
    private const short Piece = 1317;
    private const short Stone = 1833;
    private const short StoneNpc = 930;
    private const short TimeSpace = 529;

    private TestWorld World;
    private ClientSession _session;
    private GameObject.Services.HiddenTimeSpaceService.HiddenTimeSpaceService _service;
    private Mock<ITimeSpaceEntryService> _entry;
    private Mock<IQuestService> _quests;

    [TestInitialize]
    public async Task SetupAsync()
    {
        World = await TestWorld.CreateAsync();
        World.ItemList.Add(new Item { Type = NoscorePocketType.Main, VNum = Rod, ItemType = ItemType.Magical, Effect = ItemEffectType.DowsingRod });
        World.ItemList.Add(new Item { Type = NoscorePocketType.Main, VNum = ShiningRod, ItemType = ItemType.Magical, Effect = ItemEffectType.DowsingRod, EffectValue = 1 });
        World.ItemList.Add(new Item { Type = NoscorePocketType.Main, VNum = Piece, ItemType = ItemType.Production, Effect = ItemEffectType.OpenProduction });
        World.ItemList.Add(new Item
        {
            Type = NoscorePocketType.Main, VNum = Stone, ItemType = ItemType.Special, Effect = ItemEffectType.HiddenTimeSpaceStone,
            EffectValue = TimeSpace, HiddenTimeSpaceMapId = TestWorld.TestMapId
        });
        World.Inject(new List<NpcMonsterDto> { new() { NpcMonsterVNum = StoneNpc, MaxHp = 100 } });
        World.Inject<IItemCatalog>(new ItemCatalog(World.ItemList));
        _entry = World.Freeze<Mock<ITimeSpaceEntryService>>();
        _quests = World.Freeze<Mock<IQuestService>>();
        _service = World.Create<GameObject.Services.HiddenTimeSpaceService.HiddenTimeSpaceService>();
        _session = await World.CreateSessionAsync();
        _session.Character.MapInstance = World.GetBaseMap(TestWorld.TestMapId);
        Give(Rod, 3);
        Give(Piece, 1);
    }

    [TestMethod]
    public async Task ASearchFarFromTheEnergyFieldPointsTowardsItAndUsesOneRod()
    {
        StandAt(6, 8);

        await _service.SearchAsync(_session);

        PacketAssert.AreEqual(new HidnPacket { Angle = HundredthsAngle.FromRadians(Math.Atan2(-8, -6)), PositionX = 6, PositionY = 8 },
            _session.LastPackets.OfType<HidnPacket>().Single());
        Assert.AreEqual(2, _session.Character.Inventory.CountItem(Rod));
        Assert.IsFalse(_session.LastPackets.OfType<MsgiPacket>().Any());
    }

    [TestMethod]
    public async Task ASearchWithinFiveCellsFindsTheEnergyField()
    {
        StandAt(3, 4);

        await _service.SearchAsync(_session);

        Assert.IsFalse(_session.LastPackets.OfType<HidnPacket>().Any());
        PacketAssert.AreEqual(I18NPackets.Msgi(MessageType.Default, Game18NConstString.DiscoveredEnergyField),
            _session.LastPackets.OfType<MsgiPacket>().Single());
        Assert.IsTrue(_service.CanRaise(_session.Character, World.ItemList.Single(s => s.VNum == Stone)));
    }

    [TestMethod]
    public async Task TheEnergyFieldStaysWhereTheFirstSearchPutIt()
    {
        StandAt(6, 8);
        await _service.SearchAsync(_session);
        World.Random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns((int _, int max) => max - 1);
        StandAt(1, 1);

        await _service.SearchAsync(_session);

        Assert.AreEqual(Game18NConstString.DiscoveredEnergyField, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
    }

    [TestMethod]
    public async Task NoSearchStartsOnAMapWithoutAHiddenTimeSpace()
    {
        _session.Character.MapInstance = World.GetBaseMap(TestWorld.ShopMapId);

        await _service.SearchAsync(_session);

        Assert.IsFalse(_service.CanSearch(_session.Character, World.ItemList.Single(s => s.VNum == Rod)));
        Assert.AreEqual(3, _session.Character.Inventory.CountItem(Rod));
    }

    [TestMethod]
    public async Task AStoneCannotRiseBeforeItsEnergyFieldIsFound()
    {
        await RaiseAsync();

        Assert.IsFalse(_session.Character.MapInstance.EnumerateNpcs().Any());
        Assert.AreEqual(1, _session.Character.Inventory.CountItem(Piece));
        Assert.AreEqual(Game18NConstString.CantUseIt, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
    }

    [TestMethod]
    public async Task TheStoneRisesOnTheFoundEnergyFieldUnderItsOwnersName()
    {
        StandAt(2, 2);
        await _service.SearchAsync(_session);

        await RaiseAsync();

        var stone = _session.Character.MapInstance.EnumerateNpcs().Single();
        Assert.AreEqual(StoneNpc, stone.NpcMonster?.NpcMonsterVNum);
        Assert.AreEqual((short)0, stone.PositionX);
        Assert.AreEqual((short)0, stone.PositionY);
        var shown = _session.Character.MapInstance.LastPackets.OfType<InPacket>().Single(p => p.VisualId == stone.VisualId).InNonPlayerSubPacket;
        Assert.AreEqual(Game18NConstString.HiddenTimeSpaceOf, shown?.Title);
        Assert.AreEqual(_session.Character.Name, shown?.TitleArguments[0]);
        Assert.AreEqual(0, _session.Character.Inventory.CountItem(Piece));
        Assert.AreEqual(Game18NConstString.TimeSpaceStoneCreated, _session.LastPackets.OfType<MsgiPacket>().Last().Message);
        Assert.IsFalse(_service.CanRaise(_session.Character, World.ItemList.Single(s => s.VNum == Stone)));
    }

    [TestMethod]
    public async Task AskingTheStoneShowsItsTimeSpaceAndStartingEntersIt()
    {
        StandAt(2, 2);
        await _service.SearchAsync(_session);
        await RaiseAsync();

        Assert.IsTrue(await _service.TryRequestAsync(_session, new TreqPacket { X = 0, Y = 0 }));
        Assert.IsTrue(await _service.TryRequestAsync(_session, new TreqPacket { X = 0, Y = 0, StartPress = true }));

        _entry.Verify(e => e.ShowAsync(_session, It.Is<ScriptedInstance>(s => s.Script == "timespace-529" && s.TimeSpaceId == TimeSpace), false), Times.Once);
        _entry.Verify(e => e.EnterAsync(_session, It.Is<ScriptedInstance>(s => s.Script == "timespace-529"), false, false,
            It.IsAny<Func<Task>>()), Times.Once);
    }

    [TestMethod]
    public async Task EnteringTakesTheStoneDown()
    {
        StandAt(2, 2);
        await _service.SearchAsync(_session);
        await RaiseAsync();
        _entry.Setup(e => e.EnterAsync(It.IsAny<ClientSession>(), It.IsAny<ScriptedInstance>(), false, false, It.IsAny<Func<Task>?>()))
            .Returns((ClientSession _, ScriptedInstance _, bool _, bool _, Func<Task>? onEntering) => onEntering?.Invoke() ?? Task.CompletedTask);

        await _service.TryRequestAsync(_session, new TreqPacket { X = 0, Y = 0, StartPress = true });

        Assert.IsFalse(_session.Character.MapInstance.EnumerateNpcs().Any());
        Assert.AreEqual(Game18NConstString.DowsingDataResetExplorationCompleted, _session.LastPackets.OfType<SayiPacket>().Last().Message);
    }

    [TestMethod]
    public async Task AnotherPlayerCannotOpenTheStone()
    {
        StandAt(2, 2);
        await _service.SearchAsync(_session);
        await RaiseAsync();
        var other = await World.CreateSessionAsync();
        other.Character.MapInstance = _session.Character.MapInstance;
        other.Character.PositionX = 1;
        other.Character.PositionY = 1;

        Assert.IsTrue(await _service.TryRequestAsync(other, new TreqPacket { X = 0, Y = 0, StartPress = true }));

        _entry.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task ARequestWhereNoStoneStandsIsLeftToTheOtherEntrances()
    {
        Assert.IsFalse(await _service.TryRequestAsync(_session, new TreqPacket { X = 0, Y = 0 }));
    }

    [TestMethod]
    public async Task TheShiningRodFindsThePlaceAQuestLeavesToItsMap()
    {
        var quest = HoldHiddenPlaceQuest();
        _session.Character.Inventory.Clear();
        Give(ShiningRod, 2);
        StandAt(6, 8);
        await _service.SearchAsync(_session);
        Assert.AreEqual(1, _session.LastPackets.OfType<HidnPacket>().Count());
        _quests.Verify(q => q.CompleteQuestAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<CharacterQuest>()), Times.Never);
        StandAt(3, 4);

        await _service.SearchAsync(_session);

        _quests.Verify(q => q.CompleteQuestAsync(It.IsAny<PlayerComponentBundle>(), quest), Times.Once);
        Assert.AreEqual(0, _session.Character.Inventory.CountItem(ShiningRod));
        Assert.IsFalse(_session.Character.HasEnergyField);
        Assert.IsFalse(_session.Character.EnergyFieldFound);
    }

    [TestMethod]
    public async Task AnOrdinaryRodDoesNotFindAQuestsPlace()
    {
        HoldHiddenPlaceQuest();

        await _service.SearchAsync(_session);

        Assert.AreEqual(3, _session.Character.Inventory.CountItem(Rod));
        _quests.Verify(q => q.CompleteQuestAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<CharacterQuest>()), Times.Never);
    }

    private CharacterQuest HoldHiddenPlaceQuest()
    {
        _session.Character.MapInstance = World.GetBaseMap(TestWorld.ShopMapId);
        var quest = new CharacterQuest
        {
            QuestId = 6100,
            Quest = new Quest
            {
                QuestId = 6100, QuestType = QuestType.GoTo, TargetMap = TestWorld.ShopMapId, TargetX = -1, TargetY = -1, QuestObjectives = []
            }
        };
        _session.Character.Quests.TryAdd(Guid.NewGuid(), quest);
        return quest;
    }

    private Task RaiseAsync() => _service.RaiseAsync(_session, World.ItemList.Single(s => s.VNum == Stone),
        [new RecipeItemDto { ItemVNum = Piece, Amount = 1 }]);

    private void StandAt(short x, short y)
    {
        _session.Character.PositionX = x;
        _session.Character.PositionY = y;
    }

    private void Give(short vnum, short amount)
    {
        var item = InventoryItemInstance.Create(World.GenerateItemProvider().Create(vnum, amount), _session.Character.CharacterId);
        World.InventoryService.AddItemToPocket(_session.Character, item);
    }
}
