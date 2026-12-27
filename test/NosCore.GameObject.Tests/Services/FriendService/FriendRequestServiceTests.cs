//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Core;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FriendService;
using NosCore.Packets.ClientPackets.Relations;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Relations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Character = NosCore.Data.WebApi.Character;

namespace NosCore.GameObject.Tests.Services.FriendService
{
    [TestClass]
    public class FriendRequestServiceTests
    {
        private TestWorld World;
        private static readonly ILogger<NosCore.GameObject.Services.BroadcastService.SessionRegistry> Logger = new Mock<ILogger<NosCore.GameObject.Services.BroadcastService.SessionRegistry>>().Object;
        private IDao<CharacterRelationDto, Guid> CharacterRelationDao;
        private Mock<IPubSubHub> ConnectedAccountHttpClient => World.PubSubHub;
        private Mock<IChannelHub> ChannelHub;
        private NosCore.GameObject.Services.FriendService.FriendRequestService FriendRequests;
        private Mock<IFriendHub> FriendHttpClient => World.FriendHub;
        private FriendRequestRegistry FriendRequestHolder;
        private ClientSession Session;
        private ClientSession TargetSession;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            TargetSession = await World.CreateSessionAsync();
            CharacterRelationDao = World.CharacterRelationDao;
            ChannelHub = new Mock<IChannelHub>();
            ChannelHub.Setup(s => s.GetCommunicationChannels())
                .ReturnsAsync(new List<ChannelInfo>
                {
                    new ChannelInfo { Host = "127.0.0.1", Type = ServerType.WorldServer, Id = 1 }
                });
            FriendRequestHolder = World.Create<FriendRequestRegistry>();
            ConnectedAccountHttpClient.Setup(s => s.GetSubscribersAsync())
                .ReturnsAsync(new List<Subscriber>
                {
                    new Subscriber
                    {
                        ChannelId = 1,
                        ConnectedCharacter = new Character { Id = TargetSession.Character.CharacterId }
                    },
                    new Subscriber
                    {
                        ChannelId = 1,
                        ConnectedCharacter = new Character { Id = Session.Character.CharacterId }
                    }
                });
            FriendRequests = new NosCore.GameObject.Services.FriendService.FriendRequestService(
                FriendHttpClient.Object,
                new FriendListService(FriendHttpClient.Object, ConnectedAccountHttpClient.Object),
                ConnectedAccountHttpClient.Object,
                World.Create<NosCore.GameObject.Services.BroadcastService.SessionRegistry>(),
                World.Clock, World.GameLanguageLocalizer);
        }

        private NosCore.GameObject.Services.FriendService.FriendService CreateFriendService()
        {
            return new NosCore.GameObject.Services.FriendService.FriendService(
                new Mock<ILogger<NosCore.GameObject.Services.FriendService.FriendService>>().Object,
                CharacterRelationDao,
                World.CharacterDao,
                FriendRequestHolder,
                ConnectedAccountHttpClient.Object,
                ChannelHub.Object,
                World.LogLanguageLocalizer);
        }

        [TestMethod]
        public async Task AcceptingFriendRequestShouldCreateMutualRelation()
        {
            await new Spec("Accepting friend request should create mutual relation")
                .Given(AFriendRequestExists)
                .WhenAsync(AcceptingTheFriendRequest)
                .Then(TwoFriendRelationsShouldBeCreated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AddingFriendWhenTargetDisconnectedShouldFail()
        {
            await new Spec("Adding friend when target disconnected should fail")
                .WhenAsync(AttemptingToAddFriend)
                .Then(NoRelationShouldBeCreated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AcceptingUnrequestedFriendShouldFail()
        {
            await new Spec("Accepting unrequested friend should fail")
                .WhenAsync(AttemptingToAcceptNonExistentRequest)
                .Then(NoRelationShouldBeCreated)
                .And(TheSenderCanNoLongerAccept)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SendingTheSameFriendRequestTwiceShouldKeepOnePendingRequest()
        {
            await new Spec("Sending the same friend request twice should keep one pending request")
                .WhenAsync(TheServiceReceivesAFriendRequestAsync)
                .AndAsync(TheServiceReceivesAFriendRequestAsync)
                .Then(OnePendingRequestShouldExist)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RequestingAFriendWhoBlacklistedTheSenderShouldBeRefused()
        {
            await new Spec("Requesting a friend who blacklisted the sender should be refused")
                .GivenAsync(TheTargetBlacklistedTheSenderAsync)
                .WhenAsync(TheServiceReceivesAFriendRequestAsync)
                .Then(TheResultShouldBe_, LanguageKey.BLACKLIST_BLOCKED)
                .And(NoPendingRequestShouldExist)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RequestingAFriendWhoBlacklistedSomeoneElseShouldBeSent()
        {
            await new Spec("Requesting a friend who blacklisted someone else should be sent")
                .GivenAsync(TheTargetBlacklistedSomeoneElseAsync)
                .WhenAsync(TheServiceReceivesAFriendRequestAsync)
                .Then(TheResultShouldBe_, LanguageKey.FRIEND_REQUEST_SENT)
                .And(OnePendingRequestShouldExist)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SendingAFriendRequestTwiceWithinTheCooldownShouldAskTheTargetOnce()
        {
            await new Spec("Sending a friend request twice within the cooldown should ask the target once")
                .Given(TheHubAcceptsFriendRequests)
                .WhenAsync(TheSenderSendsAFriendRequestAsync)
                .AndAsync(TheSenderSendsAFriendRequestAsync)
                .Then(TheTargetShouldBeAsked_Times, 1)
                .And(TheSenderShouldBeToldToWait)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SendingAFriendRequestAgainAfterTheCooldownShouldAskTheTargetAgain()
        {
            await new Spec("Sending a friend request again after the cooldown should ask the target again")
                .Given(TheHubAcceptsFriendRequests)
                .WhenAsync(TheSenderSendsAFriendRequestAsync)
                .And(TheCooldownPasses)
                .AndAsync(TheSenderSendsAFriendRequestAsync)
                .Then(TheTargetShouldBeAsked_Times, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARequestToSomeoneNotOnTheChannelSaysTheyAreAway()
        {
            await new Spec("A friend request to a character not on this channel says they are not logged in")
                .WhenAsync(TheSenderAsksSomeoneNotOnTheChannelAsync)
                .Then(TheHubIsNotAsked)
                .And(TheSenderIsTold_, Game18NConstString.PlayerIsNotLoggedIn)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(LanguageKey.FRIENDLIST_FULL, Game18NConstString.MaxFriendReachedAdd)]
        [DataRow(LanguageKey.BLACKLIST_BLOCKED, Game18NConstString.AlreadyBlacklisted)]
        [DataRow(LanguageKey.ALREADY_FRIEND, Game18NConstString.RegisteredAsFriend)]
        public async Task ARefusedRequestTellsTheSenderWhy(LanguageKey result, Game18NConstString message)
        {
            await new Spec("A refused friend request tells the sender why")
                .Given(TheHubAnswers_, result)
                .WhenAsync(TheSenderSendsAFriendRequestAsync)
                .Then(TheSenderIsTold_, message)
                .And(TheTargetShouldBeAsked_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAcceptForSomeoneWhoseListIsFullTellsThem()
        {
            await new Spec("Accepting someone whose friend list has filled up tells them, not the one accepting")
                .Given(TheHubAnswers_, LanguageKey.FRIENDLIST_FULL_FOR_TARGET)
                .WhenAsync(TheSenderSendsAFriendRequestAsync)
                .Then(TheTargetIsTold_, Game18NConstString.MaxFriendReached)
                .And(TheSenderGetsNoMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARequestToSomeoneBlockingRequestsNamesThem()
        {
            await new Spec("A friend request to someone blocking requests tells the sender by name")
                .Given(TheHubAnswers_, LanguageKey.FRIEND_REQUEST_BLOCKED)
                .WhenAsync(TheSenderSendsAFriendRequestAsync)
                .Then(TheSenderIsToldTheTargetBlocksRequests)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARequestAsksTheTargetWithTheSendersName()
        {
            await new Spec("A friend request asks the target with the sender's name")
                .Given(TheHubAnswers_, LanguageKey.FRIEND_REQUEST_SENT)
                .WhenAsync(TheSenderSendsAFriendRequestAsync)
                .Then(TheTargetIsAskedToBecomeFriends)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAddedFriendIsAnnouncedToBoth()
        {
            await new Spec("An accepted friend request is announced to both and refreshes both lists")
                .Given(TheHubAnswers_, LanguageKey.FRIEND_ADDED)
                .WhenAsync(TheSenderSendsAFriendRequestAsync)
                .Then(BothAreToldTheyAreRegistered)
                .And(BothGetTheirFriendListRefreshed)
                .And(EachGetsTheListBeforeTheConfirmation)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARejectedRequestTellsTheRequester()
        {
            await new Spec("A rejected friend request tells the character who asked")
                .Given(TheHubAnswers_, LanguageKey.FRIEND_REJECTED)
                .WhenAsync(TheSenderSendsAFriendRequestAsync)
                .Then(TheTargetIsTold_, Game18NConstString.YouAreBlocked)
                .And(TheSenderGetsNoMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARequestToAPlayerWhoJustLeftSaysTheyAreAway()
        {
            await new Spec("A friend request to a player who just left the world says they are not logged in")
                .Given(TheHubAnswers_, LanguageKey.USER_NOT_CONNECTED)
                .WhenAsync(TheSenderSendsAFriendRequestAsync)
                .Then(TheSenderIsTold_, Game18NConstString.PlayerIsNotLoggedIn)
                .ExecuteAsync();
        }

        private void TheHubAnswers_(LanguageKey result)
        {
            FriendHttpClient.Setup(s => s.AddFriendAsync(It.IsAny<FriendShipRequest>())).ReturnsAsync(result);
            FriendRequests = World.Create<NosCore.GameObject.Services.FriendService.FriendRequestService>();
        }

        private Task TheSenderAsksSomeoneNotOnTheChannelAsync() =>
            FriendRequests.RequestAsync(Session, new FinsPacket { CharacterId = 99999, Type = FinsPacketType.Requested });

        private void TheHubIsNotAsked() =>
            FriendHttpClient.Verify(s => s.AddFriendAsync(It.IsAny<FriendShipRequest>()), Times.Never);

        private void TheSenderGetsNoMessage() =>
            Assert.IsFalse(Session.LastPackets.Any(p => p is InfoiPacket or Infoi2Packet));

        private void TheSenderIsTold_(Game18NConstString message) =>
            PacketAssert.AreEqual(new InfoiPacket { Message = message }, Session.LastPackets.OfType<InfoiPacket>().Single());

        private void TheTargetIsTold_(Game18NConstString message) =>
            PacketAssert.AreEqual(new InfoiPacket { Message = message }, TargetSession.LastPackets.OfType<InfoiPacket>().Single());

        private void TheSenderIsToldTheTargetBlocksRequests() =>
            PacketAssert.AreEqual(new Infoi2Packet
            {
                Message = Game18NConstString.HAsFriendRequestBlocked,
                ArgumentType = 1,
                Game18NArguments = { TargetSession.Character.Name },
            }, Session.LastPackets.OfType<Infoi2Packet>().Single());

        private void TheTargetIsAskedToBecomeFriends() =>
            PacketAssert.AreEqual(new Dlgi2Packet
            {
                Question = Game18NConstString.AskBecomeFriend,
                ArgumentType = 1,
                Game18NArguments = { Session.Character.Name },
                YesPacket = new FinsPacket { Type = FinsPacketType.Accepted, CharacterId = Session.Character.VisualId },
                NoPacket = new FinsPacket { Type = FinsPacketType.Rejected, CharacterId = Session.Character.VisualId },
            }, TargetSession.LastPackets.OfType<Dlgi2Packet>().Single());

        private void BothAreToldTheyAreRegistered()
        {
            TheSenderIsTold_(Game18NConstString.Registered);
            TheTargetIsTold_(Game18NConstString.Registered);
        }

        private void BothGetTheirFriendListRefreshed()
        {
            Assert.AreEqual(1, Session.LastPackets.OfType<FinitPacket>().Count());
            Assert.AreEqual(1, TargetSession.LastPackets.OfType<FinitPacket>().Count());
        }

        private void EachGetsTheListBeforeTheConfirmation()
        {
            foreach (var packets in new[] { Session.LastPackets, TargetSession.LastPackets })
            {
                var sent = packets.ToList();
                Assert.IsTrue(sent.FindIndex(p => p is FinitPacket) < sent.FindIndex(p => p is InfoiPacket));
            }
        }

        private LanguageKey _result;

        private async Task TheServiceReceivesAFriendRequestAsync() =>
            _result = await CreateFriendService().AddFriendAsync(Session.Character.CharacterId,
                TargetSession.Character.CharacterId, FinsPacketType.Requested);

        private Task TheTargetBlacklistedTheSenderAsync() => TheTargetBlacklistsAsync(Session.Character.CharacterId);

        private async Task TheTargetBlacklistedSomeoneElseAsync()
        {
            var someoneElse = await World.CreateSessionAsync();
            await TheTargetBlacklistsAsync(someoneElse.Character.CharacterId);
        }

        private Task TheTargetBlacklistsAsync(long characterId) =>
            CharacterRelationDao.TryInsertOrUpdateAsync(new CharacterRelationDto
            {
                CharacterRelationId = Guid.NewGuid(),
                CharacterId = TargetSession.Character.CharacterId,
                RelatedCharacterId = characterId,
                RelationType = CharacterRelationType.Blocked
            });

        private void TheResultShouldBe_(LanguageKey expected) => Assert.AreEqual(expected, _result);

        private void OnePendingRequestShouldExist() =>
            Assert.AreEqual(1, FriendRequestHolder.GetRequestsForCharacter(Session.Character.CharacterId).Count());

        private void NoPendingRequestShouldExist() =>
            Assert.IsFalse(FriendRequestHolder.GetRequestsForCharacter(Session.Character.CharacterId).Any());

        private void TheHubAcceptsFriendRequests()
        {
            FriendHttpClient.Setup(s => s.AddFriendAsync(It.IsAny<FriendShipRequest>()))
                .ReturnsAsync(LanguageKey.FRIEND_REQUEST_SENT);
            FriendRequests = World.Create<NosCore.GameObject.Services.FriendService.FriendRequestService>();
        }

        private Task TheSenderSendsAFriendRequestAsync() =>
            FriendRequests.RequestAsync(Session, new FinsPacket
            {
                CharacterId = TargetSession.Character.CharacterId,
                Type = FinsPacketType.Requested
            });

        private void TheCooldownPasses() => World.Clock.Advance(Duration.FromSeconds(6));

        private void TheTargetShouldBeAsked_Times(int times) =>
            Assert.AreEqual(times, TargetSession.LastPackets.OfType<Dlgi2Packet>().Count());

        private void TheSenderShouldBeToldToWait() =>
            Assert.AreEqual(Game18NConstString.CannotSendInvite, Session.LastPackets.OfType<InfoiPacket>().Last().Message);

        private void AFriendRequestExists()
        {
            FriendRequestHolder.RegisterRequest(Guid.NewGuid(),
                new FriendRequest(new(TargetSession.Character.CharacterId, 0), new(Session.Character.CharacterId, 0)));
        }

        private async Task AcceptingTheFriendRequest()
        {
            var finsPacket = new FinsPacket
            {
                CharacterId = TargetSession.Character.CharacterId,
                Type = FinsPacketType.Accepted
            };
            var friend = CreateFriendService();
            FriendHttpClient.Setup(s => s.AddFriendAsync(It.IsAny<FriendShipRequest>()))
                .Returns(friend.AddFriendAsync(Session.Character.CharacterId,
                    finsPacket.CharacterId, finsPacket.Type));
            await FriendRequests.RequestAsync(Session, finsPacket);
        }

        private void TwoFriendRelationsShouldBeCreated()
        {
            Assert.AreEqual(2, CharacterRelationDao.LoadAll().Count());
        }

        private async Task AttemptingToAddFriend()
        {
            var finsPacket = new FinsPacket
            {
                CharacterId = TargetSession.Character.CharacterId,
                Type = FinsPacketType.Requested
            };
            var friend = CreateFriendService();
            FriendHttpClient.Setup(s => s.AddFriendAsync(It.IsAny<FriendShipRequest>()))
                .Returns(friend.AddFriendAsync(Session.Character.CharacterId,
                    finsPacket.CharacterId, finsPacket.Type));
            await FriendRequests.RequestAsync(Session, finsPacket);
        }

        private void NoRelationShouldBeCreated()
        {
            Assert.IsFalse(CharacterRelationDao.LoadAll().Any());
        }

        private async Task AttemptingToAcceptNonExistentRequest()
        {
            var finsPacket = new FinsPacket
            {
                CharacterId = TargetSession.Character.CharacterId,
                Type = FinsPacketType.Accepted
            };
            var friend = CreateFriendService();
            FriendHttpClient.Setup(s => s.AddFriendAsync(It.IsAny<FriendShipRequest>()))
                .Returns(friend.AddFriendAsync(Session.Character.CharacterId,
                    finsPacket.CharacterId, finsPacket.Type));
            await FriendRequests.RequestAsync(Session, finsPacket);
        }

        private void TheSenderCanNoLongerAccept() => TheSenderIsTold_(Game18NConstString.YouCanNoLongerAccept);
    }
}
