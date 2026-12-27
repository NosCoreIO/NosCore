//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class TargetInfoTests
    {
        [TestMethod]
        public async Task SelectingAPlayerShowsTheirLevelAndHealth()
        {
            await using var alice = await Harness.EnterAsync("Alice");
            await using var bob = await Harness.EnterAsync("Bob", x: 81, configure: c => c.Level = 42);

            await alice.SendAsync(new NcifPacket { Type = VisualType.Player, TargetId = bob.CharacterId });

            var stats = await alice.ExpectAsync<StPacket>(p => p.VisualId == bob.CharacterId, "Bob's stats");
            Assert.AreEqual((VisualType.Player, (byte)42), (stats.Type, stats.Level));
            Assert.AreEqual(Math.Min(100, stats.CurrentHp / (stats.MaxHp / 100)), stats.HpPercentage,
                $"the bar matches {stats.CurrentHp}/{stats.MaxHp}");
        }

        [TestMethod]
        public async Task SelectingAMonsterShowsItsLevelAndHealth()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 58, 58);

            await alice.SendAsync(new NcifPacket { Type = VisualType.Monster, TargetId = WorldData.SturdyMonster });

            var stats = await alice.ExpectAsync<StPacket>(p => p.VisualId == WorldData.SturdyMonster, "the monster's stats");
            Assert.AreEqual((VisualType.Monster, (byte)1, 100000), (stats.Type, stats.Level, stats.MaxHp));
        }

        [TestMethod]
        [SilentRequest("ncif", "the client only selects what it shows")]
        public async Task SelectingAMonsterOnAnotherMapShowsNothing()
        {
            await using var alice = await Harness.EnterAsync("Alice");
            var asked = alice.Mark();

            await alice.SendAsync(new NcifPacket { Type = VisualType.Monster, TargetId = WorldData.SturdyMonster });

            Assert.IsTrue(await alice.NoneSinceAsync<StPacket>(asked, p => p.VisualId == WorldData.SturdyMonster, System.TimeSpan.FromSeconds(1)));
        }

        [TestMethod]
        public async Task TheRecordBoxAndPlayerCardShowCommendationsAndBothContributionTotals()
        {
            await using var alice = await Harness.EnterAsync("Alice");
            var bobPlayer = await Harness.AddPlayerAsync("Bob", x: 81, configure: c =>
            {
                c.Level = 42;
                c.Compliment = 7;
                c.RankingMonthAt = SystemClock.Instance.GetCurrentInstant();
                c.Act4ResetAt = c.RankingMonthAt;
                c.MonthlyAct4Points = 1700;
                c.Act4Points = 200;
            });
            await using var bob = Harness.Client(bobPlayer);
            var login = await bob.EnterWorldAsync(bobPlayer.Slot);
            PacketAssert.AreEqual(new ScrPacket { Compliments = 7, MonthlyCombatPoints = 1700, CombatPointsLeft = 200 },
                login.OfType<ScrPacket>().Single());

            await alice.SendAsync(new ReqInfoPacket { ReqType = ReqInfoType.PlayerInfo, TargetVNum = bob.CharacterId });

            var card = await alice.ExpectAsync<TcInfoPacket>(p => p.Name == bobPlayer.Name, "Bob's card");
            Assert.AreEqual((42L, 7L), (card.Level, card.Compliments));
            Assert.AreEqual((1700L, 200L), (card.MonthlyCombatPoints, card.CombatPointsLeft));
        }

        [TestMethod]
        public async Task CommendationsOfAnEarlierMonthAreGoneOnEntering()
        {
            await using var alice = await Harness.EnterAsync("Alice");
            var bobPlayer = await Harness.AddPlayerAsync("Bob", x: 81, configure: c =>
            {
                c.Compliment = 7;
                c.MonthlyReputation = 500;
                c.RankingMonthAt = SystemClock.Instance.GetCurrentInstant() - Duration.FromDays(32);
            });
            await using (var bob = await Harness.EnterAsync(bobPlayer))
            {
                await alice.SendAsync(new ReqInfoPacket { ReqType = ReqInfoType.PlayerInfo, TargetVNum = bob.CharacterId });

                Assert.AreEqual(0L, (await alice.ExpectAsync<TcInfoPacket>(p => p.Name == bobPlayer.Name, "Bob's card")).Compliments);
            }

            await using var back = await Harness.ComeBackAsync(bobPlayer);
            Assert.AreEqual(0L, (await Harness.StoredAsync(bobPlayer.CharacterId)).MonthlyReputation, "last month's reputation is not ranked");
        }

        [TestMethod]
        public async Task AMonstersCardShowsItsTemplate()
        {
            await using var alice = await Harness.EnterAsync("Alice");

            await alice.SendAsync(new ReqInfoPacket { ReqType = ReqInfoType.NpcInfo, TargetVNum = WorldData.SturdyVNum });

            var card = await alice.ExpectAsync<EInfoNpcMonsterPacket>(p => p.NpcMonsterVNum == WorldData.SturdyVNum, "the monster's card");
            Assert.AreEqual((byte)1, card.Level);
        }
    }
}
