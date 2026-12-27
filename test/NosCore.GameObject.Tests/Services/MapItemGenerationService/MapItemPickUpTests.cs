//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.MapItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.Packets.ClientPackets.Drops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.GameObject.Services.MateService;
using NosCore.Data.Dto;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.MapItemGenerationService
{
    [TestClass]
    public class MapItemPickUpTests
    {
        private TestWorld World;
        private const short ItemVNum = 1012;
        private ClientSession Session;
        private IItemGenerationService ItemProvider;
        private NosCore.GameObject.Services.MapItemGenerationService.MapItemPickUpService PickUp;
        private InlineGameEvents<MapItemPickedUpEvent> GameEvents;
        private long MapItemVisualId;
        private Guid DroppedInstanceId;
        private ClientSession Owner;
        private const short GoldVNum = 1046;
        private const short GoldAmount = 500;
        private Mate Pet;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            ItemProvider = World.Create<ItemGenerationService>();
            var dropHandler = World.Create<DropHandler>();
            var goldHandler = World.Create<GoldDropHandler>();
            var spChargerHandler = World.Create<SpChargerHandler>();
            GameEvents = new InlineGameEvents<MapItemPickedUpEvent>(async evt =>
            {
                await dropHandler.Handle(evt);
                await goldHandler.Handle(evt);
                await spChargerHandler.Handle(evt);
            });
            PickUp = new NosCore.GameObject.Services.MapItemGenerationService.MapItemPickUpService(NullLogger<NosCore.GameObject.Services.MapItemGenerationService.MapItemPickUpService>.Instance, World.DistanceCalculator,
                World.GroupLootService, World.LogLanguageLocalizer, GameEvents.Object, World.Create<MapButtonService>());
        }

        [TestMethod]
        public async Task PickingUpAnItemAlreadyTakenCancelsThePickUp()
        {
            await new Spec("Picking up an item already taken cancels the client's pick-up")
                .GivenAsync(AnItemLiesNextToTheCharacter)
                .AndAsync(TheCharacterPicksItUp)
                .WhenAsync(TheCharacterPicksItUp)
                .Then(ThePickUpIsCancelled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASuccessfulPickUpIsNotCancelled()
        {
            await new Spec("A successful pick-up is not cancelled")
                .GivenAsync(AnItemLiesNextToTheCharacter)
                .WhenAsync(TheCharacterPicksItUp)
                .Then(TheCharacterHolds_Items, 1)
                .And(NoPickUpIsCancelled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSamePickUpSentTwiceGrantsTheItemOnce()
        {
            await new Spec("The same pick-up sent twice grants the item once")
                .GivenAsync(AnItemLiesNextToTheCharacter)
                .WhenAsync(TheSamePickUpIsSentTwiceConcurrently)
                .Then(TheCharacterHolds_Items, 1)
                .And(TheItemIsNoLongerOnTheMap)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APickedUpItemGetsANewInstanceId()
        {
            await new Spec("A picked-up item gets a new instance id")
                .GivenAsync(AnItemLiesNextToTheCharacter)
                .WhenAsync(TheSamePickUpIsSentTwiceConcurrently)
                .Then(TheHeldItemHasANewInstanceId)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemOutOfReachStaysOnTheGround()
        {
            await new Spec("An item out of reach stays on the ground and the client's pick-up is cancelled")
                .GivenAsync(AnItemLiesNextToTheCharacter)
                .And(TheCharacterStandsFarAway)
                .WhenAsync(TheCharacterPicksItUp)
                .Then(TheCharacterHolds_Items, 0)
                .And(ThePickUpIsCancelled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARiderCannotPickUp()
        {
            await new Spec("A mounted character leaves the item on the ground")
                .GivenAsync(AnItemLiesNextToTheCharacter)
                .And(TheCharacterIsRiding)
                .WhenAsync(TheCharacterPicksItUp)
                .Then(TheCharacterHolds_Items, 0)
                .And(ThePickUpIsCancelled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PickUpRightAfterASkill()
        {
            await new Spec("An item can be picked up in the same instant as a skill")
                .GivenAsync(AnItemLiesNextToTheCharacter)
                .And(TheCharacterUsedASkill)
                .WhenAsync(TheCharacterPicksItUp)
                .Then(TheCharacterHolds_Items, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGroupMemberPicksUpTheOwnersDropWhenTheGroupSharesLoot()
        {
            await new Spec("A group member picks up another member's drop during the owner window when the party shares loot")
                .GivenAsync(TheCharacterIsInAPartyWithTheOwner)
                .And(TheMasterSharesLootAsAGroup)
                .And(AnItemOwnedByTheOtherMemberLiesNextToTheCharacter)
                .WhenAsync(TheCharacterPicksItUp)
                .Then(TheCharacterHolds_Items, 1)
                .And(TheItemIsNoLongerOnTheMap)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGroupMemberCannotTakeAnotherMembersTurn()
        {
            await new Spec("A group member cannot take a drop handed to another member when the party loots in turn")
                .GivenAsync(TheCharacterIsInAPartyWithTheOwner)
                .And(AnItemOwnedByTheOtherMemberLiesNextToTheCharacter)
                .WhenAsync(TheCharacterPicksItUp)
                .Then(TheCharacterHolds_Items, 0)
                .And(TheCharacterIsToldTheItemBelongsToTheParty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACharacterOutsideTheGroupCannotTakeItsDrop()
        {
            await new Spec("A character outside the party cannot take its drop during the owner window")
                .GivenAsync(TheOwnerIsInAPartyThatSharesLootWithoutTheCharacter)
                .And(AnItemOwnedByTheOtherMemberLiesNextToTheCharacter)
                .WhenAsync(TheCharacterPicksItUp)
                .Then(TheCharacterHolds_Items, 0)
                .And(TheCharacterIsToldItCannotPickThatUp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnyoneTakesADropOnceTheOwnerWindowHasPassed()
        {
            await new Spec("Anyone may take a drop once its owner window has passed")
                .GivenAsync(AnotherCharacterOwnsTheDrop)
                .And(AnItemOwnedByTheOtherMemberLiesNextToTheCharacter)
                .And(_SecondsPass, 30)
                .WhenAsync(TheCharacterPicksItUp)
                .Then(TheCharacterHolds_Items, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheOwnerWindowStillHoldsWhileTheDropLies()
        {
            await new Spec("A stranger still cannot take a drop during its owner window once the map has swept its old items")
                .GivenAsync(AnotherCharacterOwnsTheDrop)
                .And(AnItemOwnedByTheOtherMemberLiesNextToTheCharacter)
                .And(_SecondsPass, 10)
                .And(TheMapSweepsItsOldItems)
                .WhenAsync(TheCharacterPicksItUp)
                .Then(TheCharacterHolds_Items, 0)
                .And(TheCharacterIsToldItCannotPickThatUp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnyoneTakesADropBetweenTheOwnerWindowAndItsLifetime()
        {
            await new Spec("Anyone may take a drop after its owner window and before its lifetime runs out")
                .GivenAsync(AnotherCharacterOwnsTheDrop)
                .And(AnItemOwnedByTheOtherMemberLiesNextToTheCharacter)
                .And(_SecondsPass, 179)
                .And(TheMapSweepsItsOldItems)
                .WhenAsync(TheCharacterPicksItUp)
                .Then(TheCharacterHolds_Items, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADropPastItsLifetimeIsGone()
        {
            await new Spec("A drop that has lain for its whole lifetime is gone and cannot be picked up")
                .GivenAsync(AnotherCharacterOwnsTheDrop)
                .And(AnItemOwnedByTheOtherMemberLiesNextToTheCharacter)
                .And(_SecondsPass, 180)
                .And(TheMapSweepsItsOldItems)
                .WhenAsync(TheCharacterPicksItUp)
                .Then(TheCharacterHolds_Items, 0)
                .And(TheItemIsNoLongerOnTheMap)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGoldPickUpIsNotCancelled()
        {
            await new Spec("A gold pick-up that goes through is not cancelled")
                .GivenAsync(TheCharacterIsInAPartyWithTheOwner)
                .And(TheMasterSharesLootAsAGroup)
                .And(GoldOwnedByTheOtherMemberLiesNextToTheCharacter)
                .WhenAsync(TheCharacterPicksItUp)
                .Then(TheCharacterHas_Gold, (long)GoldAmount)
                .And(NoPickUpIsCancelled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SharedGoldIsNotSplit()
        {
            await new Spec("Gold a group member picks up is not split with the party")
                .GivenAsync(TheCharacterIsInAPartyWithTheOwner)
                .And(TheMasterSharesLootAsAGroup)
                .And(GoldOwnedByTheOtherMemberLiesNextToTheCharacter)
                .WhenAsync(TheCharacterPicksItUp)
                .Then(TheCharacterHas_Gold, (long)GoldAmount)
                .And(TheOwnerHas_Gold, 0L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APetTrainedToCollectPicksUpAnItemBesideIt()
        {
            await new Spec("A pet trained to collect picks up an item beside it for its owner")
                .GivenAsync(ThePetIsOut_TrainedToCollect, true)
                .AndAsync(AnItemLiesNextToTheCharacter)
                .WhenAsync(ThePetPicksItUp)
                .Then(TheCharacterHolds_Items, 1)
                .And(TheItemIsNoLongerOnTheMap)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUntrainedPetLeavesTheItem()
        {
            await new Spec("A pet that was never trained to collect leaves the item where it is")
                .GivenAsync(ThePetIsOut_TrainedToCollect, false)
                .AndAsync(AnItemLiesNextToTheCharacter)
                .WhenAsync(ThePetPicksItUp)
                .Then(TheCharacterHolds_Items, 0)
                .ExecuteAsync();
        }

        private async Task AnotherCharacterOwnsTheDrop() => Owner = await World.CreateSessionAsync();

        private async Task TheCharacterIsInAPartyWithTheOwner()
        {
            await AnotherCharacterOwnsTheDrop();
            var group = new NosCore.GameObject.Services.GroupService.Group(GroupType.Group, World.SessionGroupFactory);
            Owner.Character.JoinGroup(group);
            Session.Character.JoinGroup(group);
        }

        private async Task TheOwnerIsInAPartyThatSharesLootWithoutTheCharacter()
        {
            await AnotherCharacterOwnsTheDrop();
            var third = await World.CreateSessionAsync();
            var group = new NosCore.GameObject.Services.GroupService.Group(GroupType.Group, World.SessionGroupFactory);
            Owner.Character.JoinGroup(group);
            third.Character.JoinGroup(group);
            TheMasterSharesLootAsAGroup();
        }

        private void TheMasterSharesLootAsAGroup() => Owner.Character.GroupSharing = true;

        private void AnItemOwnedByTheOtherMemberLiesNextToTheCharacter() =>
            MapItemVisualId = World.MapItemProvider.NotNull().Create(Session.Character.MapInstance,
                ItemProvider.Create(ItemVNum, 1), Session.Character.PositionX, Session.Character.PositionY,
                Owner.Character.CharacterId, Owner.Character.GroupSharing).VisualId;

        private void GoldOwnedByTheOtherMemberLiesNextToTheCharacter()
        {
            World.ItemList.Add(new ItemDto
            {
                VNum = GoldVNum, Type = NoscorePocketType.Main, ItemType = ItemType.Map, Effect = ItemEffectType.Gold, Name = new I18NString { [RegionType.EN] = "Gold" }
            });
            Session.Character.Gold = 0;
            Owner.Character.Gold = 0;
            ItemProvider = World.Create<ItemGenerationService>();
            MapItemVisualId = World.MapItemProvider.NotNull().Create(Session.Character.MapInstance,
                World.GenerateItemProvider().Create(GoldVNum, GoldAmount), Session.Character.PositionX, Session.Character.PositionY,
                Owner.Character.CharacterId, Owner.Character.GroupSharing).VisualId;
        }

        private void _SecondsPass(int seconds) => World.Clock.AdvanceSeconds(seconds);

        private void TheCharacterIsRiding() => Session.Character.Mount();

        private void TheCharacterUsedASkill() => Session.Character.LastSkillUse = World.Clock.GetCurrentInstant();

        private void TheMapSweepsItsOldItems() =>
            new MapItemDespawnSystem().TakeExpired(Session.Character.MapInstance.EcsWorld, World.Clock.GetCurrentInstant(), []);

        private async Task TheCharacterPicksItUp()
        {
            await PickUp.PickUpAsync(Session, new GetPacket { PickerType = VisualType.Player, VisualId = MapItemVisualId });
        }

        private void TheCharacterStandsFarAway() => Session.Character.PositionX += 20;

        private void ThePickUpIsCancelled() =>
            PacketAssert.AreEqual(new CancelPacket { Type = CancelPacketType.CancelPicking, TargetId = MapItemVisualId },
                Session.LastPackets.OfType<CancelPacket>().Single());

        private void NoPickUpIsCancelled() =>
            Assert.IsFalse(Session.LastPackets.OfType<CancelPacket>().Any());

        private void TheCharacterIsToldItCannotPickThatUp() => TheCharacterIsTold_(Game18NConstString.UnableToPickUp);

        private void TheCharacterIsToldTheItemBelongsToTheParty() => TheCharacterIsTold_(Game18NConstString.ItemBelongsToGroup);

        private void TheCharacterIsTold_(Game18NConstString message)
        {
            var packet = Session.LastPackets.OfType<SayiPacket>().LastOrDefault();
            Assert.IsNotNull(packet);
            Assert.AreEqual(message, packet.Message);
            Assert.IsNotNull(Session.Character.MapInstance.TryGetMapItem(MapItemVisualId));
        }

        private async Task ThePetIsOut_TrainedToCollect(bool trained)
        {
            Pet = TestMates.Pet(Session.Character.CharacterId);
            Pet.CanPickUp = trained;
            Session.Character.Mates[Pet.MateTransportId] = Pet;
            await Pet.SpawnAsync(Session.Character, Session.Character.MapInstance,
                Session.Character.PositionX, Session.Character.PositionY, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
        }

        private async Task ThePetPicksItUp()
        {
            await PickUp.PickUpAsync(Session, new GetPacket
            {
                PickerType = VisualType.Npc,
                PickerId = Pet.MateTransportId,
                VisualId = MapItemVisualId
            });
        }

        private void TheCharacterHas_Gold(long gold) => Assert.AreEqual(gold, Session.Character.Gold);

        private void TheOwnerHas_Gold(long gold) => Assert.AreEqual(gold, Owner.Character.Gold);

        private async Task AnItemLiesNextToTheCharacter()
        {
            var inv = World.InventoryService.AddItemToPocket(Session.Character,
                InventoryItemInstance.Create(ItemProvider.Create(ItemVNum, 1), Session.Character.CharacterId)).NotNull().First();
            var mapItem = (await World.Create<ItemDropService>().PutItemAsync(Session, inv, 1)).NotNull();
            MapItemVisualId = mapItem.VisualId;
            DroppedInstanceId = mapItem.ItemInstance.NotNull().Id;
            Assert.AreEqual(0, Session.Character.Inventory.CountItem(ItemVNum));
        }

        private async Task TheSamePickUpIsSentTwiceConcurrently()
        {
            var packet = new GetPacket { PickerType = VisualType.Player, VisualId = MapItemVisualId };
            await Task.WhenAll(PickUp.PickUpAsync(Session, packet), PickUp.PickUpAsync(Session, packet));
        }

        private void TheCharacterHolds_Items(int amount) =>
            Assert.AreEqual(amount, Session.Character.Inventory.CountItem(ItemVNum));

        private void TheItemIsNoLongerOnTheMap() =>
            Assert.IsNull(Session.Character.MapInstance.TryGetMapItem(MapItemVisualId));

        private void TheHeldItemHasANewInstanceId()
        {
            var held = Session.Character.Inventory.Values.Single(i => i.ItemInstance.ItemVNum == ItemVNum);
            Assert.AreNotEqual(DroppedInstanceId, held.ItemInstance.Id);
        }
    }
}
