//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.ScheduledJobs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Messaging.ScheduledJobs
{
    [TestClass]
    public class StartRankingMonthHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            World.Clock.Reset(ServerTime.At(2026, 12, 1, 5, 0, 30));
        }

        [TestMethod]
        public async Task ANewMonthClearsTheComplimentsAndTheMonthsReputation()
        {
            await new Spec("At 5 AM on the first, compliments and the reputation of the month start again; the reputation itself stays")
                .Given(TheRankingMonthStartedAt, ServerTime.At(2026, 11, 2, 12, 0))
                .And(TheCharacterHas_Compliments, (short)7)
                .AndAsync(TheCharacterEarns_ReputationAsync, 400L)
                .WhenAsync(TheJobRunsAsync)
                .Then(TheCharacterShouldHave_ComplimentsAnd_ReputationThisMonth, (short)0, 0L)
                .And(TheReputationShouldBe_, 400L)
                .And(TheRecordBoxShouldShowNoCompliments)
                .And(TheMapShouldSeeNoCompliments)
                .And(TheCharacterIsToldThePopularityRankingsWereReset)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WhatWasEarnedSinceFiveStays()
        {
            await new Spec("A character that already started this month keeps what it earned since")
                .Given(TheRankingMonthStartedAt, ServerTime.At(2026, 12, 1, 5, 0, 10))
                .And(TheCharacterHas_Compliments, (short)1)
                .AndAsync(TheCharacterEarns_ReputationAsync, 20L)
                .WhenAsync(TheJobRunsAsync)
                .Then(TheCharacterShouldHave_ComplimentsAnd_ReputationThisMonth, (short)1, 20L)
                .And(TheCharacterIsNotTold)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LostReputationIsNotTakenOffTheMonth()
        {
            await new Spec("Losing reputation does not lower what was earned this month")
                .Given(TheRankingMonthStartedAt, ServerTime.At(2026, 12, 1, 5, 0, 10))
                .AndAsync(TheCharacterEarns_ReputationAsync, 20L)
                .WhenAsync(TheCharacterEarns_ReputationAsync, -5L)
                .Then(TheCharacterShouldHave_ComplimentsAnd_ReputationThisMonth, (short)0, 20L)
                .And(TheReputationShouldBe_, 15L)
                .ExecuteAsync();
        }

        private void TheRankingMonthStartedAt(Instant at)
        {
            Session.Character.RankingMonthAt = at;
            Session.Character.Reputation = 0;
            Session.Character.Compliment = 0;
        }

        private void TheCharacterHas_Compliments(short compliments) => Session.Character.Compliment = compliments;

        private Task TheCharacterEarns_ReputationAsync(long amount) =>
            Session.Character.SetReputationAsync(Session.Character.Reputation + amount);

        private Task TheJobRunsAsync() => World.Create<StartRankingMonthHandler>().Handle(new StartRankingMonthMessage());

        private void TheCharacterShouldHave_ComplimentsAnd_ReputationThisMonth(short compliments, long reputation)
        {
            Assert.AreEqual(compliments, Session.Character.Compliment);
            Assert.AreEqual(reputation, Session.Character.MonthlyReputation);
        }

        private void TheReputationShouldBe_(long reputation) => Assert.AreEqual(reputation, Session.Character.Reputation);

        private void TheRecordBoxShouldShowNoCompliments() =>
            Assert.AreEqual(0, Session.LastPackets.OfType<ScrPacket>().Single().Compliments);

        private void TheMapShouldSeeNoCompliments() =>
            PacketAssert.AreEqual(new ServerComplPacket { VisualId = Session.Character.CharacterId, Compliment = 0 },
                Session.Character.MapInstance.LastPackets.OfType<ServerComplPacket>().Single());

        private void TheCharacterIsToldThePopularityRankingsWereReset() => PacketAssert.AreEqual(new MsgiPacket
        {
            Type = MessageType.Default,
            Message = Game18NConstString.PopularityRankingsReset,
        }, Session.LastPackets.OfType<MsgiPacket>().Single());

        private void TheCharacterIsNotTold() => Assert.IsFalse(Session.LastPackets.OfType<MsgiPacket>().Any());
    }
}
