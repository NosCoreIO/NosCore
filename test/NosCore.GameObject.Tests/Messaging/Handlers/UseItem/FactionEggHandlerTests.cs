using NosCore.GameObject.Ecs;
using NosCore.Dao;
using NosCore.GameObject.Services.ExchangeService;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.GameObject.Networking;
using NosCore.Networking;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Interfaces;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Data.Dto;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.FactionService;
using NosCore.GameObject.Services.FamilyService;
using FamilyAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem;

[TestClass]
public class FactionEggHandlerTests
{
    private TestWorld World;
    private ClientSession _session;
    private InventoryItemInstance _item;
    private FactionEggHandler _handler;
    private Mock<IFamilyService> _familyService;
    private Mock<IPubSubHub> _pubSubHub;

    [TestInitialize]
    public async Task SetupAsync()
    {
        World = await TestWorld.CreateAsync();
        _session = await World.CreateSessionAsync();
        _session.Character.MapInstance = World.GetBaseMap(1);
        _session.Character.Hp = 100;
        _session.Character.Faction = FactionType.Neutral;
        _session.Character.Act4Points = 123;
        var instance = new EggInstance { Amount = 2 };
        _item = _session.Character.Hold(instance, NoscorePocketType.Main, 0);
        _familyService = World.Freeze<Mock<IFamilyService>>();
        _familyService.Setup(s => s.UpdateAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<FamilyChange?>(),
            It.IsAny<IReadOnlyList<FamilyMemberChange>>())).ReturnsAsync(true);
        _pubSubHub = World.Freeze<Mock<IPubSubHub>>();
        World.UseReal<IItemDeliveryService, ItemDeliveryService>();
        World.UseReal<IFactionService, FactionService>();
        _handler = World.Create<FactionEggHandler>();
    }

    /// <summary>
    /// Verifies that each faction prompts for confirmation without consuming the egg or changing character state.
    /// </summary>
    [TestMethod]
    [DataRow(FactionType.Angel)]
    [DataRow(FactionType.Demon)]
    public async Task FirstUseAsksWithoutChangingAnything(FactionType faction)
    {
        _item.ItemInstance.Item.EffectValue = (int)faction;
        await UseAsync(0);
        AssertUnchanged();
        var question = _session.LastPackets.OfType<QnaiPacket>().Single();
        Assert.AreEqual(faction == FactionType.Angel ? Game18NConstString.MessageToChangeFactionToAngelWithPointsReset
            : Game18NConstString.MessageToChangeFactionToDemonWithPointsReset, question.Question);
        Assert.AreEqual((byte)1, ((UseItemPacket)question.YesPacket.NotNull()).Mode);
    }

    [TestMethod]
    [DataRow(FactionType.Neutral, FactionType.Angel)]
    [DataRow(FactionType.Neutral, FactionType.Demon)]
    [DataRow(FactionType.Angel, FactionType.Demon)]
    [DataRow(FactionType.Demon, FactionType.Angel)]
    public async Task ConfirmationChangesFactionAndConsumesOneEgg(FactionType previous, FactionType target)
    {
        _session.Character.Faction = previous;
        _session.Character.MapInstance.IsAct4 = true;
        _item.ItemInstance.Item.EffectValue = (int)target;
        await UseAsync(1);
        Assert.AreEqual(target, _session.Character.Faction);
        Assert.AreEqual(0, _session.Character.Act4Points);
        Assert.AreEqual((short)1, _item.ItemInstance.Amount);
        Assert.AreEqual(target, _session.LastPackets.OfType<FsPacket>().Single().Faction);
        Assert.AreEqual(target == FactionType.Angel ? InFactionType.Angel : InFactionType.Demon,
            _session.Character.Drawn().InCharacterSubPacket.NotNull().Faction);
    }

    /// <summary>
    /// Verifies that an egg matching the current faction preserves items and points and reports the matching refusal.
    /// </summary>
    [TestMethod]
    [DataRow(FactionType.Angel)]
    [DataRow(FactionType.Demon)]
    public async Task SameFactionKeepsEggAndPoints(FactionType faction)
    {
        _session.Character.Faction = faction;
        _item.ItemInstance.Item.EffectValue = (int)faction;
        await UseAsync(1);
        AssertUnchanged(faction);
        Assert.AreEqual(faction == FactionType.Angel ? Game18NConstString.AlreadyAngelFaction : Game18NConstString.AlreadyDemonFaction,
            _session.LastPackets.OfType<MsgiPacket>().Single().Message);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    public async Task FamilyMembershipIsRecheckedOnConfirmation(int mode)
    {
        _session.Character.Family = new Family();
        await UseAsync((byte)mode);
        AssertUnchanged();
        Assert.IsFalse(_session.LastPackets.OfType<QnaiPacket>().Any());
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(5)]
    [DataRow(-1)]
    [DataRow(257)]
    [DataRow(258)]
    [DataRow(int.MaxValue)]
    public async Task UnsupportedEffectValueIsIgnored(int value)
    {
        _item.ItemInstance.Item.EffectValue = value;
        await UseAsync(1);
        AssertUnchanged();
    }

    [TestMethod]
    public async Task WrongEffectIsIgnored()
    {
        _item.ItemInstance.Item.Effect = ItemEffectType.Teleport;
        await UseAsync(1);
        AssertUnchanged();
    }

    [TestMethod]
    public async Task UnknownModeIsIgnored()
    {
        await UseAsync(2);
        AssertUnchanged();
    }

    [TestMethod]
    public async Task RemovedEggCannotBeReplayed()
    {
        _session.Character.Inventory.Remove(_item.ItemInstanceId);
        await UseAsync(1);
        AssertUnchanged();
    }

    [TestMethod]
    public async Task DeadCharacterCannotUseEgg()
    {
        _session.Character.Hp = 0;
        await UseAsync(1);
        AssertUnchanged();
    }

    [TestMethod]
    public async Task JoiningFamilyAfterPromptPreventsChange()
    {
        await UseAsync(0);
        Assert.IsTrue(_session.LastPackets.OfType<QnaiPacket>().Any());
        _session.Character.Family = new Family();
        await UseAsync(1);
        AssertUnchanged();
    }

    [TestMethod]
    public async Task FinalEggIsRemovedAndCannotBeReplayed()
    {
        _item.ItemInstance.Amount = 1;
        await UseAsync(1);
        Assert.AreEqual(FactionType.Angel, _session.Character.Faction);
        Assert.AreEqual((short)0, _item.ItemInstance.Amount);
        Assert.IsNull(_session.Character.Inventory.LoadBySlotAndType(_item.Slot, _item.Type));
        PacketAssert.AreEqual(new IvnPacket { Type = PocketType.Main, IvnSubPackets = [new IvnSubPacket { Slot = 0 }] },
            _session.LastPackets.OfType<IvnPacket>().Single());
        await UseAsync(1);
        Assert.AreEqual(1, _session.LastPackets.OfType<FsPacket>().Count());
    }

    [TestMethod]
    public async Task SuccessfulChangeBroadcastsFactionToMap()
    {
        var observer = await World.CreateSessionAsync();
        observer.Character.MapInstance = _session.Character.MapInstance;
        var sessions = new Mock<ISessionGroup>();
        sessions.Setup(group => group.Broadcast(It.IsAny<IPacket[]>(), It.IsAny<ISessionMatcher>()))
            .Returns<IPacket[], ISessionMatcher>(async (packets, _) =>
            {
                foreach (var packet in packets)
                {
                    await observer.SendPacketAsync(packet);
                }
            });
        _session.Character.MapInstance.Sessions = sessions.Object;
        _session.Character.MapInstance.IsAct4 = true;
        await UseAsync(1);
        var appearance = observer.LastPackets.OfType<InPacket>().Single();
        Assert.AreEqual(_session.Character.VisualId, appearance.VisualId);
        Assert.AreEqual(InFactionType.Angel, appearance.InCharacterSubPacket.NotNull().Faction);
    }

    [TestMethod]
    public async Task ResetPointsSurvivePersistence()
    {
        await UseAsync(1);
        await World.CharacterDao.TryInsertOrUpdateAsync(CharacterMapping.Save(_session.Character)).OrThrowAsync();
        var characterId = _session.Character.CharacterId;
        var saved = await World.CharacterDao.FirstOrDefaultAsync(character =>
            character.CharacterId == characterId);
        Assert.IsNotNull(saved);
        Assert.AreEqual(0, saved.Act4Points);
    }

    [TestMethod]
    [DataRow(FactionType.Angel)]
    [DataRow(FactionType.Demon)]
    public async Task FamilyEggNeedsAFamily(FactionType faction)
    {
        _item.ItemInstance.Item.EffectValue = FamilyEgg(faction);
        await UseAsync(1);
        AssertUnchanged();
        Assert.AreEqual(faction == FactionType.Angel
                ? Game18NConstString.PlayerNotPartOfFamilyCanOnlyUseIndividualAngelEgg
                : Game18NConstString.PlayerNotPartOfFamilyCanOnlyUseIndividualDemonEgg,
            _session.LastPackets.OfType<MsgiPacket>().Single().Message);
    }

    [TestMethod]
    [DataRow(FamilyAuthority.Assistant)]
    [DataRow(FamilyAuthority.Manager)]
    [DataRow(FamilyAuthority.Member)]
    public async Task OnlyTheHeadChangesTheFamilyFaction(FamilyAuthority authority)
    {
        JoinFamily(authority, FactionType.Neutral);
        _item.ItemInstance.Item.EffectValue = FamilyEgg(FactionType.Angel);
        await UseAsync(1);
        AssertUnchanged();
        Assert.AreEqual(Game18NConstString.OnlyFamilyHeadAllowedToChangeFactions,
            _session.LastPackets.OfType<MsgiPacket>().Single().Message);
        AssertFamilyUntouched();
    }

    [TestMethod]
    [DataRow(FactionType.Angel)]
    [DataRow(FactionType.Demon)]
    public async Task FamilyEggOfTheFamilysFactionIsRefused(FactionType faction)
    {
        JoinFamily(FamilyAuthority.Head, faction);
        _item.ItemInstance.Item.EffectValue = FamilyEgg(faction);
        await UseAsync(1);
        AssertUnchanged();
        Assert.AreEqual(faction == FactionType.Angel ? Game18NConstString.AlreadyAngelFaction : Game18NConstString.AlreadyDemonFaction,
            _session.LastPackets.OfType<MsgiPacket>().Single().Message);
        AssertFamilyUntouched();
    }

    [TestMethod]
    [DataRow(FactionType.Angel)]
    [DataRow(FactionType.Demon)]
    public async Task HeadIsAskedBeforeTheFamilyChanges(FactionType faction)
    {
        JoinFamily(FamilyAuthority.Head, FactionType.Neutral);
        _item.ItemInstance.Item.EffectValue = FamilyEgg(faction);
        await UseAsync(0);
        AssertUnchanged();
        Assert.AreEqual(faction == FactionType.Angel ? Game18NConstString.MessageToChangeFactionToAngelWithPointsReset
            : Game18NConstString.MessageToChangeFactionToDemonWithPointsReset, _session.LastPackets.OfType<QnaiPacket>().Single().Question);
        AssertFamilyUntouched();
    }

    [TestMethod]
    [DataRow(FactionType.Angel)]
    [DataRow(FactionType.Demon)]
    public async Task ConfirmedFamilyEggChangesTheFamilyAndTellsEveryChannel(FactionType faction)
    {
        var family = JoinFamily(FamilyAuthority.Head, FactionType.Neutral);
        _item.ItemInstance.Item.EffectValue = FamilyEgg(faction);
        await UseAsync(1);
        Assert.AreEqual((short)1, _item.ItemInstance.Amount);
        var headId = _session.Character.CharacterId;
        _familyService.Verify(s => s.UpdateAsync(family.FamilyId, headId,
            It.Is<FamilyChange?>(c => c != null && c.FamilyFaction == faction), It.IsAny<IReadOnlyList<FamilyMemberChange>>()), Times.Once);
        _pubSubHub.Verify(s => s.SendMessageAsync(It.Is<FamilyChangedData>(d => d.FamilyId == family.FamilyId)), Times.Once);
    }

    [TestMethod]
    public async Task RefusedFamilyChangeIsNotAnnouncedAndKeepsTheEgg()
    {
        JoinFamily(FamilyAuthority.Head, FactionType.Neutral);
        _familyService.Setup(s => s.UpdateAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<FamilyChange?>(),
            It.IsAny<IReadOnlyList<FamilyMemberChange>>())).ReturnsAsync(false);
        _item.ItemInstance.Item.EffectValue = FamilyEgg(FactionType.Angel);
        await UseAsync(1);
        _pubSubHub.Verify(s => s.SendMessageAsync(It.IsAny<FamilyChangedData>()), Times.Never);
        Assert.AreEqual((short)2, _item.ItemInstance.Amount);
    }

    [TestMethod]
    public async Task AMasterThatDoesNotAnswerKeepsTheEgg()
    {
        JoinFamily(FamilyAuthority.Head, FactionType.Neutral);
        _familyService.Setup(s => s.UpdateAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<FamilyChange?>(),
            It.IsAny<IReadOnlyList<FamilyMemberChange>>())).ThrowsAsync(new MasterUnavailableException("ChangeFamily", new TimeoutException()));
        _item.ItemInstance.Item.EffectValue = FamilyEgg(FactionType.Angel);
        await Assert.ThrowsExactlyAsync<MasterUnavailableException>(() => UseAsync(1));
        _pubSubHub.Verify(s => s.SendMessageAsync(It.IsAny<FamilyChangedData>()), Times.Never);
        Assert.AreEqual((short)2, _item.ItemInstance.Amount);
    }

    private static int FamilyEgg(FactionType faction) => (int)faction + 2;

    private Family JoinFamily(FamilyAuthority authority, FactionType faction)
    {
        var family = new Family
        {
            FamilyId = 7,
            Name = "Eggs",
            FamilyFaction = faction,
            Members = [new FamilyCharacterDto { FamilyId = 7, CharacterId = _session.Character.CharacterId, Authority = authority }]
        };
        _session.Character.Family = family;
        return family;
    }

    private void AssertFamilyUntouched() =>
        _familyService.Verify(s => s.UpdateAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<FamilyChange?>(),
            It.IsAny<IReadOnlyList<FamilyMemberChange>>()), Times.Never);

    private Task UseAsync(byte mode) => _handler.HandleRoutedAsync(new ItemUsedEvent(_session, _item,
        new UseItemPacket { Type = PocketType.Main, Slot = 0, Mode = mode }));

    private void AssertUnchanged(FactionType faction = FactionType.Neutral)
    {
        Assert.AreEqual(faction, _session.Character.Faction);
        Assert.AreEqual(123, _session.Character.Act4Points);
        Assert.AreEqual((short)2, _item.ItemInstance.Amount);
        Assert.IsFalse(_session.LastPackets.OfType<FsPacket>().Any());
    }

    private sealed class EggInstance : NosCore.Data.Dto.ItemInstanceDto, IItemInstance
    {
        public new Guid Id { get; set; } = Guid.NewGuid();
        public new short ItemVNum { get; set; } = 1624;
        public Item Item { get; set; } = new()
        {
            VNum = 1624, Type = NoscorePocketType.Main,
            Effect = ItemEffectType.ChangeFaction, EffectValue = (int)FactionType.Angel
        };
        public object Clone() => MemberwiseClone();
    }
}
