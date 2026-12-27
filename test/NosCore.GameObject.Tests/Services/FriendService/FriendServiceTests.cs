//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Services.FriendService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.FriendService
{
    [TestClass]
    public class FriendServiceTests
    {
        private TestWorld World;
        private static readonly ILogger<NosCore.GameObject.Services.FriendService.FriendService> Logger = new Mock<ILogger<NosCore.GameObject.Services.FriendService.FriendService>>().Object;
        private IFriendService Service;
        private IFriendRequestRegistry FriendRequestHolder;
        private Mock<IPubSubHub> PubSubHub;
        private Mock<IChannelHub> ChannelHub;
        private long CharacterId;
        private long TargetCharacterId;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            PubSubHub = new Mock<IPubSubHub>();
            ChannelHub = new Mock<IChannelHub>();
            FriendRequestHolder = World.Create<FriendRequestRegistry>();

            ChannelHub.Setup(s => s.GetCommunicationChannels())
                .ReturnsAsync(new List<ChannelInfo>
                {
                    new ChannelInfo { Host = "127.0.0.1", Type = ServerType.WorldServer, Id = 1 }
                });

            CharacterId = 1;
            TargetCharacterId = 2;

            Service = new GameObject.Services.FriendService.FriendService(
                Logger,
                World.CharacterRelationDao,
                World.CharacterDao,
                FriendRequestHolder,
                PubSubHub.Object,
                ChannelHub.Object,
                World.LogLanguageLocalizer);
        }

        [TestMethod]
        public async Task AddingFriendWithoutRequestShouldSendRequest()
        {
            await new Spec("Adding friend without request should send request")
                .GivenAsync(BothPlayersAreOnlineSameChannel)
                .WhenAsync(AddingFriendWithoutExistingRequest)
                .Then(ResultShouldBeFriendRequestSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AcceptingFriendRequestShouldCreateMutualRelation()
        {
            await new Spec("Accepting friend request should create mutual relation")
                .GivenAsync(BothPlayersAreOnlineSameChannel)
                .And(FriendRequestExists)
                .WhenAsync(AcceptingFriendRequest)
                .ThenAsync(TwoFriendRelationsShouldExist)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RejectingFriendRequestShouldNotCreateRelation()
        {
            await new Spec("Rejecting friend request should not create relation")
                .GivenAsync(BothPlayersAreOnlineSameChannel)
                .And(FriendRequestExists)
                .WhenAsync(RejectingFriendRequest)
                .ThenAsync(NoFriendRelationShouldExist)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(FinsPacketType.Accepted)]
        [DataRow(FinsPacketType.Rejected)]
        public async Task AnsweringTheSameQuestionTwiceAsksNobody(FinsPacketType answer)
        {
            await BothPlayersAreOnlineSameChannel();
            FriendRequestExists();
            await RejectingFriendRequest();

            AddFriendResult = await Service.AddFriendAsync(CharacterId, TargetCharacterId, answer);

            Assert.AreEqual(LanguageKey.FRIEND_REQUEST_ANSWERED, AddFriendResult);
            Assert.IsEmpty(FriendRequestHolder.GetRequestsForCharacter(CharacterId));
            await NoFriendRelationShouldExist();
        }

        [TestMethod]
        public async Task SomeoneWhoRefusesRequestsCanStillDeclineOne()
        {
            await BothPlayersAreOnlineSameChannel();
            FriendRequestExists();
            TargetBlocksFriendRequests();

            await RejectingFriendRequest();

            Assert.AreEqual(LanguageKey.FRIEND_REJECTED, AddFriendResult);
            Assert.IsEmpty(FriendRequestHolder.GetRequestsForCharacter(CharacterId));
        }

        [TestMethod]
        public async Task AddingFriendWhenAlreadyFriendsShouldReturnAlreadyFriend()
        {
            await new Spec("Adding friend when already friends should return already friend")
                .GivenAsync(BothPlayersAreOnlineSameChannel)
                .AndAsync(PlayersAreAlreadyFriends)
                .And(FriendRequestExists)
                .WhenAsync(AcceptingFriendRequest)
                .Then(ResultShouldBeAlreadyFriend)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AddingBlockedPlayerAsFriendShouldReturnBlacklistBlocked()
        {
            await new Spec("Adding blocked player as friend should return blacklist blocked")
                .GivenAsync(BothPlayersAreOnlineSameChannel)
                .AndAsync(TargetIsBlocked)
                .And(FriendRequestExists)
                .WhenAsync(AcceptingFriendRequest)
                .Then(ResultShouldBeBlacklistBlocked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AddingFriendWhoBlocksFriendRequestsShouldBeRefused()
        {
            await new Spec("Adding a friend who blocks friend requests should be refused")
                .GivenAsync(BothPlayersAreOnlineSameChannel)
                .And(TargetBlocksFriendRequests)
                .WhenAsync(AddingFriendWithoutExistingRequest)
                .Then(ResultShouldBeFriendRequestBlocked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneWhoRefusesRequestsCanStillAskOthers()
        {
            await BothPlayersAreOnlineSameChannel();
            TargetBlocksFriendRequests();

            var asked = await Service.AddFriendAsync(TargetCharacterId, CharacterId, FinsPacketType.Requested);

            Assert.AreEqual(LanguageKey.FRIEND_REQUEST_SENT, asked);
        }

        [TestMethod]
        [DataRow(FinsPacketType.Accepted)]
        [DataRow(FinsPacketType.Requested)]
        public async Task AnOpenQuestionCanBeAnsweredWithAYesWhileRefusingRequests(FinsPacketType answer)
        {
            await BothPlayersAreOnlineSameChannel();
            TargetBlocksFriendRequests();
            await Service.AddFriendAsync(TargetCharacterId, CharacterId, FinsPacketType.Requested);

            AddFriendResult = await Service.AddFriendAsync(CharacterId, TargetCharacterId, answer);

            Assert.AreEqual(LanguageKey.FRIEND_ADDED, AddFriendResult);
            await TwoFriendRelationsShouldExist();
        }

        [TestMethod]
        public async Task TurningRequestsOffAfterBeingAskedDoesNotRefuseTheYes()
        {
            await BothPlayersAreOnlineSameChannel();
            await Service.AddFriendAsync(CharacterId, TargetCharacterId, FinsPacketType.Requested);
            TargetBlocksFriendRequests();

            var answered = await Service.AddFriendAsync(TargetCharacterId, CharacterId, FinsPacketType.Accepted);

            Assert.AreEqual(LanguageKey.FRIEND_ADDED, answered);
        }

        [TestMethod]
        public async Task AddingAFiftyFirstFriendShouldBeRefused()
        {
            await new Spec("Adding a fifty-first friend should be refused")
                .GivenAsync(BothPlayersAreOnlineSameChannel)
                .AndAsync(PlayerAlreadyHas_Friends, 50)
                .WhenAsync(AddingFriendWithoutExistingRequest)
                .Then(ResultShouldBeFriendlistFull)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AddingAFiftiethFriendShouldBeAllowed()
        {
            await new Spec("Adding a fiftieth friend should be allowed")
                .GivenAsync(BothPlayersAreOnlineSameChannel)
                .AndAsync(PlayerAlreadyHas_Friends, 49)
                .WhenAsync(AddingFriendWithoutExistingRequest)
                .Then(ResultShouldBeFriendRequestSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GetFriendsListShouldReturnFriends()
        {
            await new Spec("Get friends list should return friends")
                .GivenAsync(BothPlayersAreOnlineSameChannel)
                .AndAsync(PlayersAreAlreadyFriends)
                .WhenAsync(GettingFriendsList)
                .Then(ListShouldContainTarget)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DeletingFriendShouldRemoveBothRelations()
        {
            await new Spec("Deleting friend should remove both relations")
                .GivenAsync(BothPlayersAreOnlineSameChannel)
                .AndAsync(PlayersAreAlreadyFriends)
                .WhenAsync(DeletingFriend)
                .Then(DeleteShouldSucceed)
                .ThenAsync(NoFriendRelationShouldExist)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DeletingNonExistentFriendShouldReturnFalse()
        {
            await new Spec("Deleting non-existent friend should return false")
                .WhenAsync(DeletingNonExistentFriend)
                .Then(DeleteShouldFail)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FriendListAsksTheHubsOnceWhateverItsLength()
        {
            await new Spec("Friend list asks the hubs once whatever its length")
                .GivenAsync(ThreeFriendsOfWhichOneIsOnline)
                .WhenAsync(GettingFriendsList)
                .Then(HubsShouldBeAskedOnce)
                .And(EveryFriendShouldBeListedWithItsNameAndStatus)
                .ExecuteAsync();
        }

        private LanguageKey? AddFriendResult;
        private readonly Dictionary<long, (string Name, bool Online)> ExpectedFriends = new();

        private async Task ThreeFriendsOfWhichOneIsOnline()
        {
            CharacterId = (await World.CreateSessionAsync()).Character.CharacterId;
            for (var i = 0; i < 3; i++)
            {
                var friend = (await World.CreateSessionAsync()).Character;
                ExpectedFriends[friend.CharacterId] = (friend.Name, i == 0);
                await World.CharacterRelationDao.TryInsertOrUpdateAsync(new CharacterRelationDto
                {
                    CharacterId = CharacterId,
                    RelatedCharacterId = friend.CharacterId,
                    RelationType = CharacterRelationType.Friend
                }).OrThrowAsync();
            }

            PubSubHub.Setup(s => s.GetSubscribersAsync())
                .ReturnsAsync(ExpectedFriends.Where(f => f.Value.Online)
                    .Select(f => new Subscriber { ChannelId = 1, ConnectedCharacter = new Character { Id = f.Key } })
                    .ToList());
        }

        private void HubsShouldBeAskedOnce()
        {
            PubSubHub.Verify(s => s.GetSubscribersAsync(), Times.Once);
            ChannelHub.Verify(s => s.GetCommunicationChannels(), Times.Once);
        }

        private void EveryFriendShouldBeListedWithItsNameAndStatus()
        {
            Assert.AreEqual(ExpectedFriends.Count, FriendsList.Count);
            foreach (var friend in FriendsList)
            {
                Assert.AreEqual(ExpectedFriends[friend.CharacterId].Name, friend.CharacterName);
                Assert.AreEqual(ExpectedFriends[friend.CharacterId].Online, friend.IsConnected);
            }
        }


        private List<CharacterRelationStatus> FriendsList;
        private bool DeleteResult;
        private Guid? FriendRelationId;

        [TestMethod]
        public async Task TwoFriendsMarry()
        {
            await RelateAsync(CharacterId, TargetCharacterId, CharacterRelationType.Friend);

            Assert.IsTrue(await Service.MarryAsync(CharacterId, TargetCharacterId));
            Assert.AreEqual(2, (await World.CharacterRelationDao.Where(s => s.RelationType == CharacterRelationType.Spouse).ToListAsync()).Count());
            Assert.AreEqual(0, (await World.CharacterRelationDao.Where(s => s.RelationType == CharacterRelationType.Friend).ToListAsync()).Count());
        }

        [TestMethod]
        public async Task StrangersCannotMarry()
        {
            Assert.IsFalse(await Service.MarryAsync(CharacterId, TargetCharacterId));
        }

        [TestMethod]
        public async Task AMarriedCharacterCannotMarryAgain()
        {
            await RelateAsync(CharacterId, TargetCharacterId, CharacterRelationType.Friend);
            await RelateAsync(CharacterId, 3, CharacterRelationType.Spouse);

            Assert.IsFalse(await Service.MarryAsync(CharacterId, TargetCharacterId));
            Assert.AreEqual(2, (await World.CharacterRelationDao.Where(s => s.RelationType == CharacterRelationType.Friend).ToListAsync()).Count());
        }

        [TestMethod]
        public async Task SeparatingRemovesBothSidesAndNamesTheSpouse()
        {
            await RelateAsync(CharacterId, TargetCharacterId, CharacterRelationType.Spouse);

            Assert.AreEqual(TargetCharacterId, await Service.SeparateAsync(CharacterId));
            Assert.AreEqual(0, (await World.CharacterRelationDao.Where(s => s.RelationType == CharacterRelationType.Spouse).ToListAsync()).Count());
        }

        [TestMethod]
        public async Task SeparatingWithoutASpouseDoesNothing()
        {
            Assert.IsNull(await Service.SeparateAsync(CharacterId));
        }

        // The master stops after its first write to the relations.
        private GameObject.Services.FriendService.FriendService StoppingAfterOneWrite()
        {
            var stored = World.CharacterRelationDao;
            var written = false;
            Task<T> Write<T>(Func<Task<T>> write)
            {
                if (written)
                {
                    throw new InvalidOperationException("the master has stopped");
                }

                written = true;
                return write();
            }

            var dao = new Mock<IDao<CharacterRelationDto, Guid>>();
            dao.Setup(s => s.Where(It.IsAny<Expression<Func<CharacterRelationDto, bool>>>()))
                .Returns((Expression<Func<CharacterRelationDto, bool>> filter) => stored.Where(filter));
            dao.Setup(s => s.FirstOrDefaultAsync(It.IsAny<Expression<Func<CharacterRelationDto, bool>>>()))
                .Returns((Expression<Func<CharacterRelationDto, bool>> filter) => stored.FirstOrDefaultAsync(filter));
            dao.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<CharacterRelationDto>()))
                .Returns((CharacterRelationDto relation) => Write(() => stored.TryInsertOrUpdateAsync(relation)));
            dao.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<CharacterRelationDto>>()))
                .Returns((IEnumerable<CharacterRelationDto> relations) => Write(() => stored.TryInsertOrUpdateAsync(relations)));
            dao.Setup(s => s.TryDeleteAsync(It.IsAny<Guid>()))
                .Returns((Guid id) => Write(() => stored.TryDeleteAsync(id)));
            dao.Setup(s => s.TryDeleteAsync(It.IsAny<IEnumerable<Guid>>()))
                .Returns((IEnumerable<Guid> ids) => Write(() => stored.TryDeleteAsync(ids)));
            return new GameObject.Services.FriendService.FriendService(Logger, dao.Object, World.CharacterDao, FriendRequestHolder,
                PubSubHub.Object, ChannelHub.Object, World.LogLanguageLocalizer);
        }

        private Task<List<CharacterRelationDto>> RelationsAsync(CharacterRelationType type) =>
            World.CharacterRelationDao.Where(s => s.RelationType == type).ToListAsync();

        [TestMethod]
        public async Task BothSidesOfAFriendshipAreStoredAtOnce()
        {
            await BothPlayersAreOnlineSameChannel();
            FriendRequestExists();

            Assert.AreEqual(LanguageKey.FRIEND_ADDED,
                await StoppingAfterOneWrite().AddFriendAsync(CharacterId, TargetCharacterId, FinsPacketType.Accepted));

            CollectionAssert.AreEquivalent(new[] { (CharacterId, TargetCharacterId), (TargetCharacterId, CharacterId) },
                (await RelationsAsync(CharacterRelationType.Friend)).Select(s => (s.CharacterId, s.RelatedCharacterId)).ToArray());
        }

        [TestMethod]
        public async Task BothSpousesAreMarriedAtOnce()
        {
            await RelateAsync(CharacterId, TargetCharacterId, CharacterRelationType.Friend);

            Assert.IsTrue(await StoppingAfterOneWrite().MarryAsync(CharacterId, TargetCharacterId));

            Assert.HasCount(2, await RelationsAsync(CharacterRelationType.Spouse));
        }

        [TestMethod]
        public async Task BothSpousesAreSeparatedAtOnce()
        {
            await RelateAsync(CharacterId, TargetCharacterId, CharacterRelationType.Spouse);

            Assert.AreEqual(TargetCharacterId, await StoppingAfterOneWrite().SeparateAsync(CharacterId));

            Assert.IsEmpty(await RelationsAsync(CharacterRelationType.Spouse));
        }

        [TestMethod]
        public async Task BothSidesOfAFriendshipEndAtOnce()
        {
            await RelateAsync(CharacterId, TargetCharacterId, CharacterRelationType.Friend);
            var relation = (await RelationsAsync(CharacterRelationType.Friend)).First();

            Assert.IsTrue(await StoppingAfterOneWrite().DeleteAsync(relation.CharacterRelationId));

            Assert.IsEmpty(await RelationsAsync(CharacterRelationType.Friend));
        }

        [TestMethod]
        public async Task AnUnknownAnswerDropsTheRequest()
        {
            await BothPlayersAreOnlineSameChannel();
            FriendRequestExists();

            await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
                Service.AddFriendAsync(CharacterId, TargetCharacterId, (FinsPacketType)99));

            Assert.IsEmpty(FriendRequestHolder.GetRequestsForCharacter(CharacterId));
            Assert.AreEqual(0, (await World.CharacterRelationDao.Where(s => s.RelationType == CharacterRelationType.Friend).ToListAsync()).Count());
        }

        [TestMethod]
        public async Task AnsweringARequestFromAPlayerWhoLeftDropsTheRequest()
        {
            await BothPlayersAreOnlineSameChannel();
            FriendRequestExists();
            PubSubHub.Setup(s => s.GetSubscribersAsync())
                .ReturnsAsync(new List<Subscriber>
                {
                    new Subscriber { ChannelId = 1, ConnectedCharacter = new Character { Id = CharacterId, FriendRequestBlocked = false } }
                });

            var result = await Service.AddFriendAsync(CharacterId, TargetCharacterId, FinsPacketType.Accepted);

            Assert.AreEqual(LanguageKey.USER_NOT_CONNECTED, result);
            Assert.IsEmpty(FriendRequestHolder.GetRequestsForCharacter(CharacterId));
            Assert.AreEqual(0, (await World.CharacterRelationDao.Where(s => s.RelationType == CharacterRelationType.Friend).ToListAsync()).Count());
        }

        [TestMethod]
        [DataRow(1L, 0L)]
        [DataRow(0L, 1L)]
        public async Task ARequestEndsWhenEitherSideLeavesTheGame(long askerSession, long askedSession)
        {
            await BothPlayersAreOnlineSameChannel();
            FriendRequestExists();
            PubSubHub.Setup(s => s.GetSubscribersAsync())
                .ReturnsAsync(new List<Subscriber>
                {
                    new Subscriber { Id = askedSession, ChannelId = 1, ConnectedCharacter = new Character { Id = CharacterId } },
                    new Subscriber { Id = askerSession, ChannelId = 1, ConnectedCharacter = new Character { Id = TargetCharacterId } }
                });

            var result = await Service.AddFriendAsync(CharacterId, TargetCharacterId, FinsPacketType.Requested);

            Assert.AreEqual(LanguageKey.FRIEND_REQUEST_SENT, result);
            Assert.AreEqual(CharacterId, FriendRequestHolder.GetRequestsForCharacter(CharacterId).Single().Value.Sender.CharacterId);
        }

        [TestMethod]
        public async Task AOneSidedFriendshipIsNotDeleted()
        {
            await BothPlayersAreOnlineSameChannel();
            var relation = await World.CharacterRelationDao.TryInsertOrUpdateAsync(new CharacterRelationDto
            {
                CharacterId = CharacterId, RelatedCharacterId = TargetCharacterId, RelationType = CharacterRelationType.Friend
            });

            Assert.IsFalse(await Service.DeleteAsync(relation.NotNull().CharacterRelationId));
            Assert.AreEqual(1, (await World.CharacterRelationDao.Where(s => s.RelationType == CharacterRelationType.Friend).ToListAsync()).Count());
        }

        private async Task RelateAsync(long first, long second, CharacterRelationType type)
        {
            await World.CharacterRelationDao.TryInsertOrUpdateAsync(new CharacterRelationDto
            {
                CharacterRelationId = Guid.NewGuid(), CharacterId = first, RelatedCharacterId = second, RelationType = type
            }).OrThrowAsync();
            await World.CharacterRelationDao.TryInsertOrUpdateAsync(new CharacterRelationDto
            {
                CharacterRelationId = Guid.NewGuid(), CharacterId = second, RelatedCharacterId = first, RelationType = type
            }).OrThrowAsync();
        }

        private async Task BothPlayersAreOnlineSameChannel()
        {
            var session1 = await World.CreateSessionAsync();
            var session2 = await World.CreateSessionAsync();
            CharacterId = session1.Character.CharacterId;
            TargetCharacterId = session2.Character.CharacterId;

            PubSubHub.Setup(s => s.GetSubscribersAsync())
                .ReturnsAsync(new List<Subscriber>
                {
                    new Subscriber { ChannelId = 1, ConnectedCharacter = new Character { Id = CharacterId, FriendRequestBlocked = false } },
                    new Subscriber { ChannelId = 1, ConnectedCharacter = new Character { Id = TargetCharacterId, FriendRequestBlocked = false } }
                });
        }

        private void TargetBlocksFriendRequests()
        {
            PubSubHub.Setup(s => s.GetSubscribersAsync())
                .ReturnsAsync(new List<Subscriber>
                {
                    new Subscriber { ChannelId = 1, ConnectedCharacter = new Character { Id = CharacterId, FriendRequestBlocked = false } },
                    new Subscriber { ChannelId = 1, ConnectedCharacter = new Character { Id = TargetCharacterId, FriendRequestBlocked = true } }
                });
        }

        private void FriendRequestExists()
        {
            FriendRequestHolder.RegisterRequest(Guid.NewGuid(), new FriendRequest(new(TargetCharacterId, 0), new(CharacterId, 0)));
        }

        private async Task PlayersAreAlreadyFriends()
        {
            var relation1 = new CharacterRelationDto
            {
                CharacterId = CharacterId,
                RelatedCharacterId = TargetCharacterId,
                RelationType = CharacterRelationType.Friend
            };
            var inserted = await World.CharacterRelationDao.TryInsertOrUpdateAsync(relation1).OrThrowAsync();
            FriendRelationId = inserted.CharacterRelationId;

            var relation2 = new CharacterRelationDto
            {
                CharacterId = TargetCharacterId,
                RelatedCharacterId = CharacterId,
                RelationType = CharacterRelationType.Friend
            };
            await World.CharacterRelationDao.TryInsertOrUpdateAsync(relation2).OrThrowAsync();
        }

        private async Task PlayerAlreadyHas_Friends(int count)
        {
            for (var i = 0; i < count; i++)
            {
                await World.CharacterRelationDao.TryInsertOrUpdateAsync(new CharacterRelationDto
                {
                    CharacterId = CharacterId,
                    RelatedCharacterId = 1000 + i,
                    RelationType = CharacterRelationType.Friend
                }).OrThrowAsync();
            }
        }

        private void ResultShouldBeFriendlistFull()
        {
            Assert.AreEqual(LanguageKey.FRIENDLIST_FULL, AddFriendResult);
        }

        private async Task TargetIsBlocked()
        {
            var relation = new CharacterRelationDto
            {
                CharacterId = CharacterId,
                RelatedCharacterId = TargetCharacterId,
                RelationType = CharacterRelationType.Blocked
            };
            await World.CharacterRelationDao.TryInsertOrUpdateAsync(relation).OrThrowAsync();
        }

        private async Task AddingFriendWithoutExistingRequest()
        {
            AddFriendResult = await Service.AddFriendAsync(CharacterId, TargetCharacterId, FinsPacketType.Requested);
        }

        private async Task AcceptingFriendRequest()
        {
            AddFriendResult = await Service.AddFriendAsync(CharacterId, TargetCharacterId, FinsPacketType.Accepted);
        }

        private async Task RejectingFriendRequest()
        {
            AddFriendResult = await Service.AddFriendAsync(CharacterId, TargetCharacterId, FinsPacketType.Rejected);
        }

        private async Task GettingFriendsList()
        {
            FriendsList = await Service.GetFriendsAsync(CharacterId);
        }

        private async Task DeletingFriend()
        {
            DeleteResult = await Service.DeleteAsync(FriendRelationId.NotNull());
        }

        private async Task DeletingNonExistentFriend()
        {
            DeleteResult = await Service.DeleteAsync(Guid.NewGuid());
        }

        private void ResultShouldBeFriendRequestSent()
        {
            Assert.AreEqual(LanguageKey.FRIEND_REQUEST_SENT, AddFriendResult);
        }

        private async Task TwoFriendRelationsShouldExist()
        {
            var relations = await World.CharacterRelationDao.Where(s => s.RelationType == CharacterRelationType.Friend).ToListAsync();
            Assert.IsNotNull(relations);
            Assert.AreEqual(2, relations.Count);
        }

        private async Task NoFriendRelationShouldExist()
        {
            var relations = await World.CharacterRelationDao.Where(s => s.RelationType == CharacterRelationType.Friend).ToListAsync();
            Assert.IsTrue(relations == null || relations.Count == 0);
        }

        private void ResultShouldBeFriendRequestBlocked()
        {
            Assert.AreEqual(LanguageKey.FRIEND_REQUEST_BLOCKED, AddFriendResult);
        }

        private void ResultShouldBeAlreadyFriend()
        {
            Assert.AreEqual(LanguageKey.ALREADY_FRIEND, AddFriendResult);
        }

        private void ResultShouldBeBlacklistBlocked()
        {
            Assert.AreEqual(LanguageKey.BLACKLIST_BLOCKED, AddFriendResult);
        }

        private void ListShouldContainTarget()
        {
            Assert.IsNotNull(FriendsList);
            Assert.IsTrue(FriendsList.Any(s => s.CharacterId == TargetCharacterId));
        }

        private void DeleteShouldSucceed()
        {
            Assert.IsTrue(DeleteResult);
        }

        private void DeleteShouldFail()
        {
            Assert.IsFalse(DeleteResult);
        }
    }
}
