//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Player;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class BuffPulseTests
    {
        private const int MostHp = 221;
        private const int MostMp = 60;
        private static readonly TimeSpan FewPulses = TimeSpan.FromSeconds(10);

        private static async Task<TestClient> BearingAsync(short card, Action<NosCore.Database.Entities.Character>? configure = null,
            bool regenerating = true)
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 40, 75, configure);
            await Harness.GiveBuffAsync(player, card, 600);
            if (!regenerating)
            {
                await Harness.GiveBuffAsync(player, WorldData.NoRestCard, 600);
            }

            var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            return alice;
        }

        // Regeneration raises the bar too, and either can land first, so a card's pulse is told
        // apart by the size of one rise between two bars.
        private static async Task<bool> RisesByAsync(TestClient client, int rise)
        {
            var waited = Stopwatch.StartNew();
            while (waited.Elapsed < FewPulses)
            {
                var hp = client.Since<StatPacket>(0).Select(p => p.Hp).ToList();
                if (hp.Zip(hp.Skip(1), (before, after) => after - before).Contains(rise))
                {
                    return true;
                }

                await Task.Delay(50);
            }

            return false;
        }

        // The card's clock starts when the character loads, so a slow entry lands the pulses
        // already due together in the first bar. Regeneration would land in the same bar, so it is held off.
        private static void AssertWholePulses(int taken, int perPulse)
        {
            Assert.IsTrue(taken > 0 && taken % perPulse == 0, $"{taken} is a whole number of {perPulse} pulses");
        }

        [TestMethod]
        public async Task ABurnTakesHpEveryPulse()
        {
            await using var alice = await BearingAsync(WorldData.BurnCard, c => c.Hp = MostHp, regenerating: false);

            var burnt = await alice.ExpectAsync<StatPacket>(p => p.Hp < MostHp, "the first pulse", FewPulses);

            AssertWholePulses(MostHp - burnt.Hp, WorldData.BurnPerPulse);
            Assert.AreEqual(MostMp, burnt.Mp, "the MP is left alone");
        }

        [TestMethod]
        public async Task ABurnOfSixSecondsTakesHpThreeTimes()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 40, 75, c => c.Hp = MostHp);
            await Harness.GiveBuffAsync(player, WorldData.BurnCard, 6);
            await Harness.GiveBuffAsync(player, WorldData.NoRestCard, 600);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);

            const int left = MostHp - 3 * WorldData.BurnPerPulse;
            await alice.ExpectSinceAsync<StatPacket>(0, p => p.Hp == left, "the third pulse", FewPulses);

            Assert.IsTrue(await alice.NoneSinceAsync<StatPacket>(0, p => p.Hp < left, TimeSpan.FromSeconds(3)), "no fourth pulse");
        }

        [TestMethod]
        public async Task ABurnNeverTakesTheLastHitPoint()
        {
            await using var alice = await BearingAsync(WorldData.BurnCard, c => c.Hp = WorldData.BurnPerPulse + 5);
            var entered = alice.Mark();

            await alice.ExpectSinceAsync<StatPacket>(entered, p => p.Hp == 1, "one hit point left", FewPulses);

            Assert.IsTrue(await alice.NoneSinceAsync<StatPacket>(entered, p => p.Hp == 0, TimeSpan.FromSeconds(3)), "the burn does not kill");
            Assert.IsFalse(alice.Since<DiePacket>(entered).Any(p => p.VisualId == alice.CharacterId), "nobody sees her die");
        }

        [TestMethod]
        public async Task AMendingCardGivesHpBackEveryPulse()
        {
            await using var alice = await BearingAsync(WorldData.MendCard, c => c.Hp = 100);

            Assert.IsTrue(await RisesByAsync(alice, WorldData.MendPerPulse), "a pulse gives back what the card mends");
        }

        [TestMethod]
        public async Task AMendingCardStopsAtTheMostHp()
        {
            await using var alice = await BearingAsync(WorldData.MendCard, c => c.Hp = MostHp - 5);

            var mended = await alice.ExpectAsync<StatPacket>(p => p.Hp > MostHp - 5, "the first pulse", FewPulses);

            Assert.AreEqual(MostHp, mended.Hp, "no more than the bar holds");
        }

        [TestMethod]
        public async Task AManaBurnTakesMpEveryPulseAndLeavesTheHp()
        {
            await using var alice = await BearingAsync(WorldData.ManaBurnCard, regenerating: false);

            var burnt = await alice.ExpectAsync<StatPacket>(p => p.Mp < MostMp, "the first pulse", FewPulses);

            AssertWholePulses(MostMp - burnt.Mp, WorldData.ManaBurnPerPulse);
            Assert.AreEqual(MostHp, burnt.Hp, "the HP is left alone");
        }

        [TestMethod]
        public async Task ARefreshingCardGivesBackAShareOfTheMostHpEveryPulse()
        {
            await using var alice = await BearingAsync(WorldData.RefreshCard, c => c.Hp = 100);

            Assert.IsTrue(await RisesByAsync(alice, MostHp * WorldData.RefreshPercent / 100), "a pulse gives back the card's share");
        }

        [TestMethod]
        public async Task ACardThatBlocksHealingStopsAMendingCard()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 40, 75, c => c.Hp = 100);
            await Harness.GiveBuffAsync(player, WorldData.MendCard, 600);
            await Harness.GiveBuffAsync(player, WorldData.HealBlockCard, 600);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);

            Assert.IsTrue(await alice.NoneSinceAsync<StatPacket>(0, p => p.Hp > 100, TimeSpan.FromSeconds(5)), "no HP comes back");
        }

        [TestMethod]
        public async Task ACardThatStopsHpLossShieldsFromABurn()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 40, 75, c => c.Hp = 150);
            await Harness.GiveBuffAsync(player, WorldData.BurnCard, 600);
            await Harness.GiveBuffAsync(player, WorldData.NumbCard, 600);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);

            Assert.IsTrue(await alice.NoneSinceAsync<StatPacket>(0, p => p.Hp < 150, TimeSpan.FromSeconds(5)), "no HP is lost");
        }

        [TestMethod]
        public async Task ACardThatHoldsEveryRecoveryStopsAMendingCard()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 40, 75, c => c.Hp = 100);
            await Harness.GiveBuffAsync(player, WorldData.MendCard, 600);
            await Harness.GiveBuffAsync(player, WorldData.NoRecoveryCard, 600);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);

            Assert.IsTrue(await alice.NoneSinceAsync<StatPacket>(0, p => p.Hp > 100, TimeSpan.FromSeconds(5)), "no HP comes back");
        }
    }
}
