//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NodaTime.Testing;
using NosCore.Core.Concurrency;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.ScheduledJobs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.SaveService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.ScheduledJobs
{
    [TestClass]
    public class SessionStateJobsTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<ISaveService> SaveService;
        private Mock<ISessionRegistry> SessionRegistry;
        private FakeClock Clock;
        private SessionPacketLock.Scope? HeldLock;
        private Task Job = Task.CompletedTask;
        private int Saves;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Clock = new FakeClock(Instant.FromUtc(2026, 1, 1, 0, 0));
            SaveService = World.Freeze<Mock<ISaveService>>();
            SaveService.Setup(s => s.SaveAsync(It.IsAny<ClientSession>()))
                .Callback(() => Saves++)
                .ReturnsAsync(true);
            SessionRegistry = World.Freeze<Mock<ISessionRegistry>>();
            SessionRegistry.Setup(s => s.GetSessions(It.IsAny<Func<ClientSession, bool>?>()))
                .Returns(() => new[] { Session });
            SessionRegistry.Setup(s => s.GetCharacters(It.IsAny<Func<PlayerComponentBundle, bool>?>()))
                .Returns(() => new[] { Session.Character });
        }

        [TestMethod]
        public async Task PeriodicSaveWaitsForThePacketInProgress()
        {
            await new Spec("Periodic save waits for the packet in progress")
                .GivenAsync(APacketIsBeingHandled)
                .When(ThePeriodicSaveRuns)
                .Then(NothingShouldBeSavedYet)
                .WhenAsync(ThePacketFinishes)
                .Then(TheCharacterShouldBeSavedOnce)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PeriodicSaveSkipsASessionHandedToAnotherChannel()
        {
            await new Spec("Periodic save skips a session handed to another channel")
                .GivenAsync(TheSessionIsHandedToAnotherChannel)
                .WhenAsync(ThePeriodicSaveRunsToTheEnd)
                .Then(NothingShouldBeSavedYet)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PeriodicSaveSkipsASessionOnTheCharacterScreen()
        {
            await new Spec("Periodic save skips a session on the character screen")
                .Given(TheSessionIsOnTheCharacterScreen)
                .WhenAsync(ThePeriodicSaveRunsToTheEnd)
                .Then(NothingShouldBeSavedYet)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DisconnectSaveWaitsForThePacketInProgress()
        {
            await new Spec("Disconnect save waits for the packet in progress")
                .GivenAsync(APacketIsBeingHandled)
                .When(TheSessionDisconnects)
                .Then(NothingShouldBeSavedYet)
                .WhenAsync(ThePacketFinishes)
                .Then(TheCharacterShouldBeSavedOnce)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DisconnectSaveIsTriedAgainWhenItIsRefused()
        {
            await new Spec("Disconnect save is tried again when the database refuses it")
                .Given(TheDatabaseRefusesTheNextSave)
                .When(TheSessionDisconnects)
                .Then(TheSessionIsStillLeaving)
                .WhenAsync(TimePassesUntilTheSessionHasLeft)
                .Then(TheCharacterShouldHaveBeenSavedOnTheSecondAttempt)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ExpiredBonusesAreRemovedAfterThePacketInProgress()
        {
            await new Spec("Expired bonuses are removed after the packet in progress")
                .Given(TheCharacterHasAnExpiredBonus)
                .AndAsync(APacketIsBeingHandled)
                .When(TheExpiredBonusCleanupRuns)
                .Then(TheBonusShouldStillBeThere)
                .WhenAsync(ThePacketFinishes)
                .Then(TheBonusShouldBeRemoved)
                .ExecuteAsync();
        }

        private void TheDatabaseRefusesTheNextSave() =>
            SaveService.Setup(s => s.SaveAsync(It.IsAny<ClientSession>())).ReturnsAsync(() => ++Saves > 1);

        private void TheSessionIsStillLeaving() => Assert.IsFalse(Job.IsCompleted);

        private async Task TimePassesUntilTheSessionHasLeft()
        {
            World.Clock.Advance(Duration.FromSeconds(1));
            await Job.WaitAsync(TimeSpan.FromSeconds(5));
        }

        private void TheCharacterShouldHaveBeenSavedOnTheSecondAttempt() => Assert.AreEqual(2, Saves);

        private async Task APacketIsBeingHandled()
        {
            HeldLock = await Session.PacketLock.AcquireAsync();
        }

        private async Task ThePacketFinishes()
        {
            HeldLock?.Dispose();
            HeldLock = null;
            await Job.WaitAsync(TimeSpan.FromSeconds(5));
        }

        private void ThePeriodicSaveRuns()
        {
            var handler = World.Create<SaveAllSessionsHandler>();
            Job = handler.Handle(new SaveAllSessionsMessage());
        }

        private Task TheSessionIsHandedToAnotherChannel() => Session.HandOverAsync();

        private void TheSessionIsOnTheCharacterScreen() => Session = World.SignInAgain(Session);

        private Task ThePeriodicSaveRunsToTheEnd()
        {
            ThePeriodicSaveRuns();
            return Job.WaitAsync(TimeSpan.FromSeconds(5));
        }

        private void TheSessionDisconnects()
        {
            Job = World.Create<SaveDisconnectHandler>().HandleDisconnectAsync(Session);
        }

        private void TheCharacterHasAnExpiredBonus()
        {
            Session.Character.StaticBonusList.Add(new StaticBonusDto
            {
                CharacterId = Session.Character.CharacterId,
                StaticBonusType = StaticBonusType.BackPack,
                DateEnd = Clock.GetCurrentInstant().Minus(Duration.FromMinutes(1))
            });
        }

        private void TheExpiredBonusCleanupRuns()
        {
            World.Inject<IClock>(Clock);
            World.Inject<IExpiredBonusService>(World.Create<ExpiredBonusService>());
            Job = World.Create<RemoveTimeoutStaticBonusesHandler>().Handle(new RemoveTimeoutStaticBonusesMessage());
        }

        private void NothingShouldBeSavedYet()
        {
            Assert.AreEqual(0, Saves);
        }

        private void TheCharacterShouldBeSavedOnce()
        {
            Assert.AreEqual(1, Saves);
        }

        private void TheBonusShouldStillBeThere()
        {
            Assert.AreEqual(1, Session.Character.StaticBonusList.Count);
        }

        private void TheBonusShouldBeRemoved()
        {
            Assert.AreEqual(0, Session.Character.StaticBonusList.Count);
        }
    }
}
