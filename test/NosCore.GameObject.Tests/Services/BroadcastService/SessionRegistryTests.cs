//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Services.BroadcastService;
using Microsoft.Extensions.Logging;
using SpecLight;
using System;
using NosCore.GameObject.Networking.ClientSession;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BroadcastService
{
    [TestClass]
    public class SessionRegistryTests
    {
        private ISessionRegistry Registry;
        private Mock<ILogger<SessionRegistry>> MockLogger;

        [TestInitialize]
        public void Setup()
        {
            MockLogger = new Mock<ILogger<SessionRegistry>>();
            Registry = new SessionRegistry(MockLogger.Object, TestLocalizers.Log);
        }

        [TestMethod]
        public async Task RegisterShouldAddSession()
        {
            await new Spec("Register should add session")
                .When(RegisteringSession)
                .Then(SessionShouldBeRetrievable)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UnregisterShouldRemoveSession()
        {
            await new Spec("Unregister should remove session")
                .Given(SessionIsRegistered)
                .When(UnregisteringSession)
                .Then(SessionShouldNotExist)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UpdateCharacterShouldAssociateCharacterWithSession()
        {
            await new Spec("Update character should associate character with session")
                .Given(SessionIsRegistered)
                .When(UpdatingCharacter)
                .Then(CharacterShouldBeAssociated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GetSenderByCharacterIdShouldReturnNullForUnknownCharacter()
        {
            await new Spec("Get sender by character ID should return null for unknown character")
                .When(GettingUnknownCharacterSender)
                .Then(SenderShouldBeNull)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow("Chosen", 0L, true)]
        [DataRow(null, 7L, true)]
        [DataRow("Other", 7L, false)]
        [DataRow(null, 8L, false)]
        public async Task APlayerIsFoundWhileTheirCharacterIsStillBeingRead(string? name, long id, bool found)
        {
            var world = await TestWorld.CreateAsync();
            var session = await world.CreateSessionAsync(isLoadingIn: true);
            session.ClearPlayerEntity();
            session.ChosenCharacter = new Data.WebApi.Character { Id = 7, Name = "Chosen" };
            Registry.Register(new SessionInfo
            {
                ChannelId = "loading", SessionId = session.SessionId, Sender = session, AccountName = "account",
                Disconnect = () => Task.CompletedTask
            });

            Assert.AreEqual(found, Registry.GetSessionPlaying(new Data.WebApi.Character { Id = id, Name = name }) == session);
        }

        [TestMethod]
        public async Task GetAllSessionsShouldReturnAllSessions()
        {
            await new Spec("Get all sessions should return all sessions")
                .Given(MultipleSessionsAreRegistered)
                .When(GettingAllSessions)
                .Then(AllSessionsShouldBeReturned)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GetSessionsByMapInstanceShouldFilterByMapInstance()
        {
            await new Spec("Get sessions by map instance should filter by map instance")
                .Given(SessionsWithDifferentMapsAreRegistered)
                .When(GettingSessionsByMapInstance)
                .Then(OnlyMatchingSessionsShouldBeReturned)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GetConnectedAccountsShouldReturnSubscriberList()
        {
            await new Spec("Get connected accounts should return subscriber list")
                .Given(SessionIsRegistered)
                .When(GettingConnectedAccounts)
                .Then(SubscriberListShouldBeReturned)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEntrantAdmittedButNotYetRegisteredHoldsItsPlace()
        {
            await new Spec("An entrant admitted but not yet registered holds its place in a channel of one")
                .Given(TheFirstEntrantIsAdmitted)
                .When(AnotherEntrantAsksToBeAdmitted)
                .Then(TheOtherEntrantShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RegisteringAnAdmittedEntrantDoesNotCountItTwice()
        {
            await new Spec("Registering an admitted entrant does not count it twice")
                .Given(TheFirstEntrantIsAdmitted)
                .And(SessionIsRegistered)
                .When(AnotherEntrantAsksToBeAdmittedToAChannelOfTwo)
                .Then(TheOtherEntrantShouldBeAdmitted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEntrantLeavingBeforeRegisteringGivesItsPlaceBack()
        {
            await new Spec("An entrant leaving before it is registered gives its place back")
                .Given(TheFirstEntrantIsAdmitted)
                .And(UnregisteringSession)
                .When(AnotherEntrantAsksToBeAdmitted)
                .Then(TheOtherEntrantShouldBeAdmitted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACharacterBackOnANewSessionIsStillFoundOnceTheOldOneIsGone()
        {
            await new Spec("A character back on a new session is still found once the old one is gone")
                .Given(MultipleSessionsAreRegistered)
                .And(UpdatingCharacter)
                .And(TheCharacterIsBackOnTheSecondSession)
                .When(UnregisteringSession)
                .Then(CharacterShouldBeAssociated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWhoHasJustLeftDoesNotHideTheOthers()
        {
            await new Spec("Looking players up by their character skips one whose character has just gone")
                .GivenAsync(TwoPlayersOfWhomTheFirstHasJustLeft)
                .Then(OnlyTheSecondPlayerIsFound)
                .ExecuteAsync();
        }

        private readonly List<ClientSession> Players = [];

        private async Task TwoPlayersOfWhomTheFirstHasJustLeft()
        {
            var world = await TestWorld.CreateAsync();
            foreach (var channelId in new[] { TestChannelId, TestChannelId2 })
            {
                var session = await world.CreateSessionAsync();
                Players.Add(session);
                Registry.Register(new SessionInfo
                {
                    ChannelId = channelId,
                    SessionId = Players.Count,
                    Sender = session,
                    AccountName = channelId,
                    Disconnect = () => Task.CompletedTask
                });
            }

            var gone = Players[0].Character;
            gone.World.DestroyEntity(gone.Entity);
        }

        private void OnlyTheSecondPlayerIsFound()
        {
            Assert.AreSame(Players[1], Registry.GetSessions(s => s.Character.Level > 0).Single());
            Assert.AreSame(Players[1], Registry.GetSession(s => s.Character.Level > 0));
            Assert.AreEqual(Players[1].Character.CharacterId, Registry.GetCharacters(c => c.Level > 0).Single().CharacterId);
        }

        private void TheCharacterIsBackOnTheSecondSession() =>
            Registry.UpdateCharacter(TestChannelId2, TestCharacterId, TestMapInstanceId);

        private const string TestChannelId = "channel-1";
        private const string TestChannelId2 = "channel-2";
        private const long TestCharacterId = 100;
        private readonly Guid TestMapInstanceId = Guid.NewGuid();
        private readonly Guid TestMapInstanceId2 = Guid.NewGuid();
        private IReadOnlyCollection<SessionInfo> Leaving = [];
        private Mock<IPacketSender> MockSender;
        private IPacketSender? ResultSender;
        private int SessionCount;
        private int FilteredSessionCount;
        private int SubscriberCount;
        private bool OtherAdmitted;

        private void TheFirstEntrantIsAdmitted() => Assert.IsTrue(Registry.TryAdmit(TestChannelId, 1));

        private void AnotherEntrantAsksToBeAdmitted() => OtherAdmitted = Registry.TryAdmit(TestChannelId2, 1);

        [TestMethod]
        public async Task NobodyIsRegisteredOnceTheChannelStops()
        {
            await new Spec("A session that signs in after a stopping channel has listed its sessions is refused")
                .Given(SessionIsRegistered)
                .When(TheChannelStops)
                .Then(TheEarlierSessionShouldBeListed)
                .And(ALaterSessionShouldBeRefused)
                .ExecuteAsync();
        }

        private void TheChannelStops() => Leaving = Registry.StopRegistering();

        private void TheEarlierSessionShouldBeListed() => Assert.AreEqual(TestChannelId, Leaving.Single().ChannelId);

        private void ALaterSessionShouldBeRefused()
        {
            Assert.IsFalse(Registry.Register(new SessionInfo { ChannelId = TestChannelId2, SessionId = 2, Sender = MockSender.Object, AccountName = "Account2", Disconnect = () => Task.CompletedTask }));
            Assert.AreEqual(1, Registry.GetAllSessions().Count());
        }

        private void AnotherEntrantAsksToBeAdmittedToAChannelOfTwo() => OtherAdmitted = Registry.TryAdmit(TestChannelId2, 2);

        private void TheOtherEntrantShouldBeRefused() => Assert.IsFalse(OtherAdmitted);

        private void TheOtherEntrantShouldBeAdmitted() => Assert.IsTrue(OtherAdmitted);

        private void RegisteringSession()
        {
            MockSender = new Mock<IPacketSender>();
            Registry.Register(new SessionInfo
            {
                ChannelId = TestChannelId,
                SessionId = 1,
                Sender = MockSender.Object,
                AccountName = "TestAccount",
                Disconnect = () => Task.CompletedTask
            });
        }

        private void SessionIsRegistered()
        {
            RegisteringSession();
        }

        private void MultipleSessionsAreRegistered()
        {
            MockSender = new Mock<IPacketSender>();
            Registry.Register(new SessionInfo { ChannelId = TestChannelId, SessionId = 1, Sender = MockSender.Object, AccountName = "Account1", Disconnect = () => Task.CompletedTask });
            Registry.Register(new SessionInfo { ChannelId = TestChannelId2, SessionId = 2, Sender = MockSender.Object, AccountName = "Account2", Disconnect = () => Task.CompletedTask });
        }

        private void SessionsWithDifferentMapsAreRegistered()
        {
            MockSender = new Mock<IPacketSender>();
            Registry.Register(new SessionInfo { ChannelId = TestChannelId, SessionId = 1, Sender = MockSender.Object, AccountName = "Account1", Disconnect = () => Task.CompletedTask });
            Registry.Register(new SessionInfo { ChannelId = TestChannelId2, SessionId = 2, Sender = MockSender.Object, AccountName = "Account2", Disconnect = () => Task.CompletedTask });
            Registry.UpdateCharacter(TestChannelId, TestCharacterId, TestMapInstanceId);
            Registry.UpdateCharacter(TestChannelId2, TestCharacterId + 1, TestMapInstanceId2);
        }

        private void UnregisteringSession()
        {
            Registry.Unregister(TestChannelId);
        }

        private void UpdatingCharacter()
        {
            Registry.UpdateCharacter(TestChannelId, TestCharacterId, TestMapInstanceId);
        }

        private void GettingUnknownCharacterSender()
        {
            ResultSender = Registry.GetSenderByCharacterId(9999);
        }

        private void GettingAllSessions()
        {
            SessionCount = Registry.GetAllSessions().Count();
        }

        private void GettingSessionsByMapInstance()
        {
            FilteredSessionCount = Registry.GetSessionsByMapInstance(TestMapInstanceId).Count();
        }

        private void GettingConnectedAccounts()
        {
            SubscriberCount = Registry.GetConnectedAccounts().Count;
        }

        private void SessionShouldBeRetrievable()
        {
            var sender = Registry.GetSenderByChannelId(TestChannelId);
            Assert.IsNotNull(sender);
        }

        private void SessionShouldNotExist()
        {
            var sender = Registry.GetSenderByChannelId(TestChannelId);
            Assert.IsNull(sender);
        }

        private void CharacterShouldBeAssociated()
        {
            var sender = Registry.GetSenderByCharacterId(TestCharacterId);
            Assert.IsNotNull(sender);
        }

        private void SenderShouldBeNull()
        {
            Assert.IsNull(ResultSender);
        }

        private void AllSessionsShouldBeReturned()
        {
            Assert.AreEqual(2, SessionCount);
        }

        private void OnlyMatchingSessionsShouldBeReturned()
        {
            Assert.AreEqual(1, FilteredSessionCount);
        }

        private void SubscriberListShouldBeReturned()
        {
            Assert.AreEqual(1, SubscriberCount);
        }
    }
}
