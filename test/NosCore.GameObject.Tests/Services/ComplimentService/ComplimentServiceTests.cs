//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.CharacterRankingService;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Algorithm.LevelRequirementService;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.ComplimentService;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Tests.Shared;
using SpecLight;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ComplimentService
{
    [TestClass]
    public class ComplimentServiceTests
    {
        private TestWorld World;
        private GameObject.Services.ComplimentService.ComplimentService Service;
        private ComplimentResult Result;
        private ClientSession Session;
        private ClientSession Target;
        private readonly List<ClientSession> Others = [];
        private short InitialCompliment;
        private readonly List<MapTypeMapDto> MapTypeMaps = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.Clock.Reset(ServerTime.At(2026, 12, 10, 12, 0));
            Session = await World.CreateSessionAsync();
            Target = await World.CreateSessionAsync();
            Session.Character.Level = 31;
            InitialCompliment = Target.Character.Compliment;
            Service = new GameObject.Services.ComplimentService.ComplimentService(World.Clock,
                World.SessionRegistry, MapTypeMaps, new LevelRequirementService(), World.Create<ISaveService>());
        }

        [TestMethod]
        public async Task ComplimentShouldIncreaseTargetCompliment()
        {
            await new Spec("Compliment should increase target compliment")
                .Given(OneHourHasPassedSinceConnection)
                .WhenAsync(ComplimentingTargetAsync)
                .Then(TargetComplimentShouldBeIncreasedBy_, 1)
                .And(TargetRecordBoxShouldShow_MoreCompliments, 1)
                .And(TheResultShouldNameTheTarget)
                .And(LastComplimentShouldBeRecorded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AComplimentBeforeTheMonthlyResetRanCountsForTheNewMonth()
        {
            await new Spec("A compliment given after 5 AM on the first starts the target's month, so the reset does not take it back")
                .Given(OneHourHasPassedSinceConnection)
                .And(TheTargetHas_ComplimentsOfAnOlderMonth, (short)7)
                .WhenAsync(ComplimentingTargetAsync)
                .Then(TheTargetsMonthShouldHaveStartedWith_Compliments, (short)1)
                .ExecuteAsync();
        }

        private void TheTargetHas_ComplimentsOfAnOlderMonth(short compliments)
        {
            Target.Character.Compliment = compliments;
            Target.Character.RankingMonthAt = World.Clock.GetCurrentInstant() - Duration.FromDays(40);
        }

        private void TheTargetsMonthShouldHaveStartedWith_Compliments(short compliments)
        {
            Assert.IsFalse(Target.Character.StartRankingMonthIfDue(World.Clock.GetCurrentInstant()));
            Assert.AreEqual(compliments, Target.Character.Compliment);
        }

        [TestMethod]
        public async Task ComplimentAtLevelThirtyShouldBeRefused()
        {
            await new Spec("Compliment at level thirty should be refused")
                .Given(SenderIsLevel_, (byte)30)
                .And(OneHourHasPassedSinceConnection)
                .WhenAsync(ComplimentingTargetAsync)
                .Then(TargetComplimentShouldBeIncreasedBy_, 0)
                .And(OutcomeShouldBe_, ComplimentOutcome.LevelTooLow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ComplimentWithinAnHourOfConnectionShouldBeRefused()
        {
            await new Spec("Compliment within an hour of connection should be refused")
                .Given(_MinutesHavePassedSinceConnection, 20)
                .WhenAsync(ComplimentingTargetAsync)
                .Then(TargetComplimentShouldBeIncreasedBy_, 0)
                .And(MinutesToWaitShouldBe_, 40L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SecondComplimentOnSameDayShouldBeRefused()
        {
            await new Spec("Second compliment on same day should be refused")
                .Given(OneHourHasPassedSinceConnection)
                .AndAsync(ComplimentingTargetAsync)
                .WhenAsync(ComplimentingTargetAsync)
                .Then(TargetComplimentShouldBeIncreasedBy_, 1)
                .And(OutcomeShouldBe_, ComplimentOutcome.AlreadyComplimentedToday)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ComplimentOnNextDayShouldSucceed()
        {
            await new Spec("Compliment on next day should succeed")
                .Given(OneHourHasPassedSinceConnection)
                .AndAsync(ComplimentingTargetAsync)
                .And(ADayHasPassed)
                .WhenAsync(ComplimentingTargetAsync)
                .Then(TargetComplimentShouldBeIncreasedBy_, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ComplimentingSelfShouldDoNothing()
        {
            await new Spec("Complimenting self finds no target")
                .Given(OneHourHasPassedSinceConnection)
                .WhenAsync(ComplimentingSelfAsync)
                .Then(SenderComplimentShouldBeUnchanged)
                .And(OutcomeShouldBe_, ComplimentOutcome.NoTarget)
                .And(LastComplimentShouldNotBeRecorded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ComplimentInGlacernonShouldBeRefused()
        {
            await new Spec("Compliment in Glacernon should be refused")
                .Given(SenderIsOnAMapOfType_, MapTypeType.Act4)
                .And(OneHourHasPassedSinceConnection)
                .WhenAsync(ComplimentingTargetAsync)
                .Then(TargetComplimentShouldBeIncreasedBy_, 0)
                .And(OutcomeShouldBe_, ComplimentOutcome.InGlacernon)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ComplimentingAbsentCharacterFindsNoTarget()
        {
            await new Spec("Complimenting an absent character finds no target")
                .Given(SenderIsLevel_, (byte)29)
                .WhenAsync(ComplimentingAbsentCharacterAsync)
                .Then(OutcomeShouldBe_, ComplimentOutcome.NoTarget)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AComplimentIsStoredForBothPlayersAtOnce()
        {
            await new Spec("A compliment is stored for the giver and the target in one save")
                .Given(OneHourHasPassedSinceConnection)
                .WhenAsync(ComplimentingTargetAsync)
                .Then(BothShouldBeSavedTogether)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AComplimentThatCannotBeStoredIsNotSpent()
        {
            await new Spec("A compliment whose save is refused leaves both players as they were")
                .Given(OneHourHasPassedSinceConnection)
                .And(SavingFails)
                .WhenAsync(ComplimentingTargetAsync)
                .Then(TargetComplimentShouldBeIncreasedBy_, 0)
                .And(OutcomeShouldBe_, ComplimentOutcome.NoTarget)
                .And(LastComplimentShouldNotBeRecorded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AQueuedComplimentIsNotSpentAfterTheTargetChangesChannel()
        {
            OneHourHasPassedSinceConnection();
            Task compliment;
            using (await Target.PacketLock.AcquireAsync())
            {
                compliment = ComplimentingTargetAsync();
                Assert.IsFalse(compliment.IsCompleted);
                await Target.HandOverAsync();
            }

            await compliment;
            OutcomeShouldBe_(ComplimentOutcome.NoTarget);
            LastComplimentShouldNotBeRecorded();
            TargetComplimentShouldBeIncreasedBy_(0);
        }

        [TestMethod]
        public async Task AComplimentToSomeoneLeavingIsNotSpent()
        {
            await new Spec("A compliment to a player on their way out, whose last save may be written, is not spent")
                .Given(OneHourHasPassedSinceConnection)
                .And(TheTargetIsLeaving)
                .WhenAsync(ComplimentingTargetAsync)
                .Then(OutcomeShouldBe_, ComplimentOutcome.NoTarget)
                .And(LastComplimentShouldNotBeRecorded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ComplimentsFromAnotherMapAtTheSameMomentAllCount()
        {
            await new Spec("Compliments given at the same moment from another map all count")
                .GivenAsync(_OthersStandOnAnotherMap, 40)
                .And(OneHourHasPassedSinceConnection)
                .WhenAsync(TheyAllComplimentTheTargetAtOnceAsync)
                .Then(TargetComplimentShouldBeIncreasedBy_, 40)
                .ExecuteAsync();
        }

        private async Task _OthersStandOnAnotherMap(int count)
        {
            for (var i = 0; i < count; i++)
            {
                var other = await World.CreateSessionAsync();
                other.Character.Level = 31;
                Others.Add(other);
            }
        }

        // Each compliment is given the way the packet handler gives it, holding the sender's own map.
        private async Task TheyAllComplimentTheTargetAtOnceAsync()
        {
            using var start = new Barrier(Others.Count);
            await Task.WhenAll(Others.Select(other => Task.Factory.StartNew(() =>
            {
                start.SignalAndWait();
                return new MapExecutor().RunHandlerAsync(() => Service.ComplimentAsync(other.Character, Target.Character.CharacterId));
            }, TaskCreationOptions.LongRunning).Unwrap()));
        }

        private void SenderIsOnAMapOfType_(MapTypeType type) =>
            MapTypeMaps.Add(new MapTypeMapDto { MapId = Session.Character.MapInstance.Map.MapId, MapTypeId = type });

        private void SavingFails() => Mock.Get(World.Create<ISaveService>())
            .Setup(s => s.SaveTogetherAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<PlayerComponentBundle>())).ReturnsAsync(false);

        private void TheTargetIsLeaving()
        {
            PlayerComponentBundle target = Target.Character;
            target.IsDisconnecting = true;
        }

        private void BothShouldBeSavedTogether()
        {
            PlayerComponentBundle sender = Session.Character;
            PlayerComponentBundle target = Target.Character;
            Mock.Get(World.Create<ISaveService>()).Verify(s => s.SaveTogetherAsync(sender, target), Times.Once);
        }

        private void SenderIsLevel_(byte level) => Session.Character.Level = level;

        private void OneHourHasPassedSinceConnection() => World.Clock.AdvanceMinutes(60);

        private void _MinutesHavePassedSinceConnection(int minutes) => World.Clock.AdvanceMinutes(minutes);

        private void ADayHasPassed() => World.Clock.AdvanceHours(24);

        private async Task ComplimentingTargetAsync()
        {
            Result = await Service.ComplimentAsync(Session.Character, Target.Character.CharacterId);
        }

        private async Task ComplimentingSelfAsync()
        {
            Result = await Service.ComplimentAsync(Session.Character, Session.Character.CharacterId);
        }

        private async Task ComplimentingAbsentCharacterAsync()
        {
            Result = await Service.ComplimentAsync(Session.Character, long.MaxValue);
        }

        private void TargetComplimentShouldBeIncreasedBy_(int amount) =>
            Assert.AreEqual(InitialCompliment + amount, Target.Character.Compliment);

        private void TargetRecordBoxShouldShow_MoreCompliments(int amount) =>
            Assert.AreEqual(InitialCompliment + amount, Target.LastPackets.OfType<ScrPacket>().Single().Compliments);

        private void SenderComplimentShouldBeUnchanged() =>
            Assert.AreEqual(InitialCompliment, Session.Character.Compliment);

        private void OutcomeShouldBe_(ComplimentOutcome outcome) => Assert.AreEqual(outcome, Result.Value);

        private void TheResultShouldNameTheTarget() =>
            Assert.AreEqual(Target.Character.CharacterId, (Result.Value as Complimented)?.Target.CharacterId);

        private void MinutesToWaitShouldBe_(long minutes) => Assert.AreEqual(minutes, (Result.Value as ComplimentTooSoon)?.MinutesToWait);

        private void LastComplimentShouldBeRecorded() =>
            Assert.AreEqual(World.Clock.GetCurrentInstant(), Session.Character.Account.LastCompliment);

        private void LastComplimentShouldNotBeRecorded() =>
            Assert.IsNull(Session.Character.Account.LastCompliment);
    }
}
