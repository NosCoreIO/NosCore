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
using NosCore.Data.Enumerations.Map;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Guri;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.SubscriberCacheService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.Tests.Shared;
using SpecLight;
using ClientGuriPacket = NosCore.Packets.ClientPackets.UI.GuriPacket;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Guri
{
    [TestClass]
    public class FriendshipWingsHandlerTests
    {
        private TestWorld World;
        private const short WingsVNum = 2160;
        private ClientSession _session;
        private ClientSession _friend;
        private ClientSession _otherFriend;
        private Mock<IFriendHub> _friendHub;
        private Mock<ISessionRegistry> _sessionRegistry;
        private Mock<IMapChangeService> _mapChangeService;
        private Mock<ISubscriberCacheService> _subscriberCache;
        private FriendshipWingsHandler _handler;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _friend = await World.CreateSessionAsync();
            _otherFriend = await World.CreateSessionAsync();
            _otherFriend.Character.MapInstance = World.GetBaseMap(1);
            _session.Character.MapInstance = World.GetBaseMap(1);
            _friend.Character.MapInstance = World.GetBaseMap(1);
            _friend.Character.PositionX = 7;
            _friend.Character.PositionY = 9;
            _friendHub = World.Freeze<Mock<IFriendHub>>();
            _friendHub.Setup(s => s.GetFriendsAsync(It.IsAny<long>())).ReturnsAsync(new List<CharacterRelationStatus>());
            _sessionRegistry = World.Freeze<Mock<ISessionRegistry>>();
            _mapChangeService = World.Freeze<Mock<IMapChangeService>>();
            _subscriberCache = World.Freeze<Mock<ISubscriberCacheService>>();
            _handler = World.Create<FriendshipWingsHandler>();
        }

        [TestMethod]
        public async Task GoStartsTheDelayBarTowardsTheFriend()
        {
            await new Spec("The Go button starts a three second bar that sends the travel request back")
                .Given(CharacterHasWings)
                .And(TheOtherCharacterIsAFriend)
                .WhenAsync(SendingArgument_, 1)
                .Then(TheDelayBarShouldTravelToTheFriend)
                .And(WingsCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WithoutWingsThePlayerIsTold()
        {
            await new Spec("Without wings the client's own No Wings of Friendship line is sent")
                .Given(TheOtherCharacterIsAFriend)
                .WhenAsync(SendingArgument_, 1)
                .Then(NoFriendshipWingsShouldBeSaid)
                .And(NoDelayBarShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneWhoIsNotAFriendCannotBeReached()
        {
            await new Spec("A character outside the friend list is ignored")
                .Given(CharacterHasWings)
                .WhenAsync(SendingArgument_, 1)
                .Then(NoDelayBarShouldBeSent)
                .And(NoMapChangeShouldHappen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TravelTakesThePlayerToTheFriendAndUsesTheWings()
        {
            await new Spec("After the bar the player lands on the friend's spot and one pair of wings is used")
                .Given(CharacterHasWings)
                .And(TheOtherCharacterIsAFriend)
                .And(TheFriendIsOnThisChannel)
                .AndAsync(TheBarHasRun)
                .WhenAsync(SendingArgument_, 2)
                .Then(ThePlayerShouldBeSentToTheFriend)
                .And(WingsCountShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASpouseIsReachedWithoutWings()
        {
            await new Spec("A married player travels to their spouse without any Wings of Friendship")
                .Given(TheOtherCharacterIsTheSpouse)
                .And(TheFriendIsOnThisChannel)
                .AndAsync(TheBarHasRun)
                .WhenAsync(SendingArgument_, 2)
                .Then(TheDelayBarShouldTravelToTheFriend)
                .And(ThePlayerShouldBeSentToTheFriend)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TravellingToTheSpouseKeepsTheWings()
        {
            await new Spec("Wings in the bag stay there when the player travels to their spouse")
                .Given(CharacterHasWings)
                .And(TheOtherCharacterIsTheSpouse)
                .And(TheFriendIsOnThisChannel)
                .AndAsync(TheBarHasRun)
                .WhenAsync(SendingArgument_, 2)
                .Then(ThePlayerShouldBeSentToTheFriend)
                .And(WingsCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TravelWithoutTheBarIsIgnored()
        {
            await new Spec("A travel request the server never started a bar for does nothing")
                .Given(CharacterHasWings)
                .And(TheOtherCharacterIsAFriend)
                .And(TheFriendIsOnThisChannel)
                .WhenAsync(SendingArgument_, 2)
                .Then(NoMapChangeShouldHappen)
                .And(WingsCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TravelBeforeTheBarEndsIsIgnored()
        {
            await new Spec("A travel request sent one second into the bar does nothing")
                .Given(CharacterHasWings)
                .And(TheOtherCharacterIsAFriend)
                .And(TheFriendIsOnThisChannel)
                .AndAsync(SendingArgument_, 1)
                .And(SecondsPass_, 1)
                .WhenAsync(SendingArgument_, 2)
                .Then(NoMapChangeShouldHappen)
                .And(WingsCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOfflineFriendKeepsTheWings()
        {
            await new Spec("When the friend is not in the game the player is told and keeps the wings")
                .Given(CharacterHasWings)
                .And(TheOtherCharacterIsAFriend)
                .AndAsync(TheBarHasRun)
                .WhenAsync(SendingArgument_, 2)
                .Then(YourFriendIsOfflineShouldBeShown)
                .And(WingsCountShouldBe_, 1)
                .And(NoMapChangeShouldHappen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFriendOnAnotherChannelIsNotCalledOffline()
        {
            await new Spec("When the friend plays on another channel the player is told so and keeps the wings")
                .Given(CharacterHasWings)
                .And(TheOtherCharacterIsAFriend)
                .And(TheFriendIsOnAnotherChannel)
                .AndAsync(TheBarHasRun)
                .WhenAsync(SendingArgument_, 2)
                .Then(TheFriendIsInADifferentPlaceShouldBeShown)
                .And(WingsCountShouldBe_, 1)
                .And(NoMapChangeShouldHappen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABarForOneFriendDoesNotTravelToAnother()
        {
            await new Spec("A travel request naming a different friend than the bar was started for does nothing")
                .Given(CharacterHasWings)
                .And(BothOtherCharactersAreFriends)
                .And(BothFriendsAreOnThisChannel)
                .AndAsync(TheBarHasRun)
                .WhenAsync(SendingTravelTowardsTheOtherFriend)
                .Then(NoMapChangeShouldHappen)
                .And(WingsCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BeingHitInterruptsTheBar()
        {
            await new Spec("A hit taken during the bar cancels it, so the travel request that follows does nothing")
                .Given(CharacterHasWings)
                .And(TheOtherCharacterIsAFriend)
                .And(TheFriendIsOnThisChannel)
                .AndAsync(SendingArgument_, 1)
                .AndAsync(ThePlayerIsHit)
                .And(SecondsPass_, 3)
                .WhenAsync(SendingArgument_, 2)
                .Then(NoMapChangeShouldHappen)
                .And(WingsCountShouldBe_, 1)
                .ExecuteAsync();
        }

        private void BothOtherCharactersAreFriends()
        {
            var selfId = _session.Character.CharacterId;
            _friendHub.Setup(s => s.GetFriendsAsync(selfId)).ReturnsAsync(new List<CharacterRelationStatus>
            {
                new() { CharacterId = _friend.Character.CharacterId, RelationType = CharacterRelationType.Friend, IsConnected = true },
                new() { CharacterId = _otherFriend.Character.CharacterId, RelationType = CharacterRelationType.Friend, IsConnected = true }
            });
        }

        private void BothFriendsAreOnThisChannel()
        {
            TheFriendIsOnThisChannel();
            var otherId = _otherFriend.Character.CharacterId;
            _sessionRegistry.Setup(s => s.GetSessionByCharacterId(otherId)).Returns(_otherFriend);
        }

        private Task SendingTravelTowardsTheOtherFriend()
        {
            return _handler.HandleRoutedAsync(new GuriPacketReceivedEvent(_session, new ClientGuriPacket
            {
                Type = GuriPacketType.FriendshipWings,
                Argument = 2,
                VisualId = _otherFriend.Character.CharacterId
            }));
        }

        private Task ThePlayerIsHit()
        {
            return World.Create<DelayInterruptionHandler>().Handle(
                new EntityDamagedEvent(_friend.Character, _session.Character, 10, false, 90, 100));
        }

        private void CharacterHasWings()
        {
            var item = new Item
            {
                VNum = WingsVNum,
                Type = NoscorePocketType.Main,
                Effect = ItemEffectType.FriendshipWings,
            };
            var inst = new ItemInstance(item) { Amount = 1 };
            _session.Character.Hold(inst, NoscorePocketType.Main, 0);
        }

        [TestMethod]
        public async Task InAct4TheWingsOnlyReachAFriendOfTheSameFaction()
        {
            await new Spec("In Act 4 a friend of the other faction cannot be reached, and the wings are kept")
                .Given(CharacterHasWings)
                .And(TheOtherCharacterIsAFriend)
                .And(TheFriendIsOnThisChannel)
                .And(BothAreInAct4As_And_, FactionType.Angel, FactionType.Demon)
                .AndAsync(TheBarHasRun)
                .WhenAsync(SendingArgument_, 2)
                .Then(NoMapChangeShouldHappen)
                .And(CanNotBeUsedHereShouldBeSaid)
                .And(WingsCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task InAct4TheWingsReachAFriendOfTheSameFaction()
        {
            await new Spec("In Act 4 a friend of the same faction is reached as usual")
                .Given(CharacterHasWings)
                .And(TheOtherCharacterIsAFriend)
                .And(TheFriendIsOnThisChannel)
                .And(BothAreInAct4As_And_, FactionType.Angel, FactionType.Angel)
                .AndAsync(TheBarHasRun)
                .WhenAsync(SendingArgument_, 2)
                .Then(ThePlayerShouldBeSentToTheFriend)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFriendInsideAnInstanceCannotBeReached()
        {
            await new Spec("The client's own line tells that the friend is not on a general field, and the wings are kept")
                .Given(CharacterHasWings)
                .And(TheOtherCharacterIsAFriend)
                .And(TheFriendIsOnThisChannel)
                .And(IsInsideAnInstance_, _friend)
                .AndAsync(TheBarHasRun)
                .WhenAsync(SendingArgument_, 2)
                .Then(NoMapChangeShouldHappen)
                .And(ThePlayerShouldBeTold_, Game18NConstString.CanNotMoveBecauseFriendNotOnGeneralField)
                .And(WingsCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheWingsDoNotLeaveAnInstance()
        {
            await new Spec("Inside an instance the player is told the wings only work on a general field")
                .Given(CharacterHasWings)
                .And(TheOtherCharacterIsAFriend)
                .And(TheFriendIsOnThisChannel)
                .And(IsInsideAnInstance_, _session)
                .AndAsync(TheBarHasRun)
                .WhenAsync(SendingArgument_, 2)
                .Then(NoMapChangeShouldHappen)
                .And(ThePlayerShouldBeTold_, Game18NConstString.CanOnlyMoveOnGeneralField)
                .And(WingsCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheWingsDoNotGetAPlayerIntoAnAreaThatRefusesThem()
        {
            await new Spec("A friend in an area the player's champion level does not open cannot be reached, and the wings are kept")
                .Given(CharacterHasWings)
                .And(TheOtherCharacterIsAFriend)
                .And(TheFriendIsOnThisChannel)
                .And(TheFriendsAreaAsksForChampionLevel_, (byte)60)
                .AndAsync(TheBarHasRun)
                .WhenAsync(SendingArgument_, 2)
                .Then(NoMapChangeShouldHappen)
                .And(ThePlayerShouldBeTold_, Game18NConstString.YouMustBeChampionLevelOr)
                .And(WingsCountShouldBe_, 1)
                .ExecuteAsync();
        }

        private void IsInsideAnInstance_(ClientSession session) => session.Character.MapInstance = World.MapInstanceGeneratorService.CreateMapInstance(
            World.GetBaseMap(1).Map, Guid.NewGuid(), false, MapInstanceType.TimeSpaceInstance);

        private void TheFriendsAreaAsksForChampionLevel_(byte level)
        {
            _session.Character.MapInstance = World.GetBaseMap(0);
            _friend.Character.MapInstance.Map.MinimumHeroLevel = level;
        }

        private void ThePlayerShouldBeTold_(Game18NConstString line) =>
            Assert.IsTrue(_session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == line));

        private void BothAreInAct4As_And_(FactionType self, FactionType friend)
        {
            _session.Character.MapInstance.IsAct4 = true;
            _session.Character.Faction = self;
            _friend.Character.Faction = friend;
        }

        private void CanNotBeUsedHereShouldBeSaid() =>
            Assert.IsTrue(_session.LastPackets.OfType<SayiPacket>().Any(p => p.Message == Game18NConstString.CanNotBeUsedHere));

        private void TheOtherCharacterIsAFriend() => TheOtherCharacterIs(CharacterRelationType.Friend);

        private void TheOtherCharacterIsTheSpouse() => TheOtherCharacterIs(CharacterRelationType.Spouse);

        private void TheOtherCharacterIs(CharacterRelationType relation)
        {
            var selfId = _session.Character.CharacterId;
            var friendId = _friend.Character.CharacterId;
            _friendHub.Setup(s => s.GetFriendsAsync(selfId)).ReturnsAsync(new List<CharacterRelationStatus>
            {
                new() { CharacterId = friendId, RelationType = relation, IsConnected = true }
            });
        }

        private void TheFriendIsOnThisChannel()
        {
            var friendId = _friend.Character.CharacterId;
            _sessionRegistry.Setup(s => s.GetSessionByCharacterId(friendId)).Returns(_friend);
        }

        private async Task TheBarHasRun()
        {
            await SendingArgument_(1);
            SecondsPass_(3);
        }

        private void SecondsPass_(int seconds) => World.Clock.AdvanceSeconds(seconds);

        private async Task SendingArgument_(int argument)
        {
            await _handler.HandleRoutedAsync(new GuriPacketReceivedEvent(_session, new ClientGuriPacket
            {
                Type = GuriPacketType.FriendshipWings,
                Argument = argument,
                VisualId = _friend.Character.CharacterId
            }));
        }

        private void TheDelayBarShouldTravelToTheFriend()
        {
            var delay = _session.LastPackets.OfType<DelayPacket>().SingleOrDefault();
            Assert.IsNotNull(delay);
            var next = ((ClientGuriPacket)delay.Packet.NotNull()).NotNull();
            Assert.AreEqual(GuriPacketType.FriendshipWings, next.Type);
            Assert.AreEqual(2, next.Argument);
            Assert.AreEqual(_friend.Character.CharacterId, next.VisualId);
        }

        private void NoDelayBarShouldBeSent() => Assert.IsFalse(_session.LastPackets.OfType<DelayPacket>().Any());

        private void NoFriendshipWingsShouldBeSaid() =>
            Assert.IsTrue(_session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.NoFriendshipWings));

        private void TheFriendIsOnAnotherChannel()
        {
            var friend = new Subscriber { ChannelId = 2, ConnectedCharacter = new Character { Id = _friend.Character.CharacterId } };
            _subscriberCache.Setup(s => s.FindAsync(It.Is<Func<Subscriber, bool>>(matches => matches(friend)))).ReturnsAsync(friend);
        }

        private void TheFriendIsInADifferentPlaceShouldBeShown() =>
            Assert.AreEqual(Game18NConstString.FriendInDifferentPlace, _session.LastPackets.OfType<MsgiPacket>().Single().Message);

        private void YourFriendIsOfflineShouldBeShown() =>
            Assert.IsTrue(_session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.YourFriendIsOffline));

        private void ThePlayerShouldBeSentToTheFriend() =>
            _mapChangeService.Verify(s => s.ChangeMapAsync(_session, (short?)1, (short?)7, (short?)9), Times.Once);

        private void NoMapChangeShouldHappen() =>
            _mapChangeService.Verify(s => s.ChangeMapAsync(It.IsAny<ClientSession>(), It.IsAny<short?>(), It.IsAny<short?>(), It.IsAny<short?>()), Times.Never);

        private void WingsCountShouldBe_(int expected) =>
            Assert.AreEqual(expected, _session.Character.Inventory.CountItem(WingsVNum));
    }
}
