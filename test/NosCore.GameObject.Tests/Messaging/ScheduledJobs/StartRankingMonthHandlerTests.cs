//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.ScheduledJobs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Messaging.ScheduledJobs
{
    [TestClass]
    public class StartRankingMonthHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private ClientSession Other;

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
                .And(LastMonthShouldShow_ComplimentsAnd_Reputation, (short)7, 400L)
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
        public async Task APlayerLeavingWhenToldDoesNotKeepTheNewsFromTheOthers()
        {
            Other = await World.CreateSessionAsync();
            await new Spec("Players who leave as they are told of the new month do not stop the others from being told")
                .Given(BothHaveComplimentsOfLastMonth)
                .And(EachLeavesAsSoonAsTheyAreTold)
                .WhenAsync(TheJobRunsAsync)
                .Then(BothWereTold)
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

        private void BothHaveComplimentsOfLastMonth()
        {
            foreach (var session in new[] { Session, Other })
            {
                session.Character.RankingMonthAt = ServerTime.At(2026, 11, 2, 12, 0);
                session.Character.Compliment = 7;
            }
        }

        private void EachLeavesAsSoonAsTheyAreTold()
        {
            foreach (var session in new[] { Session, Other })
            {
                var leaving = false;
                Mock.Get(session.ConnectedChannel).Setup(c => c.SendAsync(It.IsAny<ReadOnlyMemory<byte>>())).Returns(async () =>
                {
                    if (!leaving && session.LastPackets.OfType<MsgiPacket>().Any())
                    {
                        leaving = true;
                        await Task.WhenAny(Task.Run(() => LeaveAsync(session)), Task.Delay(200));
                    }
                });
            }
        }

        // As a disconnect does: only once no work of the player's is under way.
        private static async Task LeaveAsync(ClientSession session)
        {
            using (await session.PacketLock.AcquireAsync())
            {
                await session.ClearPlayerEntityAsync();
            }
        }

        private void BothWereTold()
        {
            Assert.AreEqual(1, Session.LastPackets.OfType<MsgiPacket>().Count());
            Assert.AreEqual(1, Other.LastPackets.OfType<MsgiPacket>().Count());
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

        private void LastMonthShouldShow_ComplimentsAnd_Reputation(short compliments, long reputation)
        {
            Assert.AreEqual(compliments, Session.Character.LastMonthCompliment);
            Assert.AreEqual(reputation, Session.Character.LastMonthReputation);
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
