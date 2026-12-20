//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ServerPackets.Player;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class LeechTests
    {
        private const int MostHp = 221;

        [TestMethod]
        public async Task ALeechingCardGivesItsBearerAShareOfTheDamageSheDeals()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 61, 59, c => c.Hp = 100);
            await Harness.GiveBuffAsync(player, WorldData.LeechCard, 600);
            await Harness.GiveBuffAsync(player, WorldData.NoRestCard, 600);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);

            var (hit, cast) = await Steps.HitUntilAsync(alice, alice, WorldData.SturdyMonster, hit => hit.Damage != 0);

            var healed = await alice.ExpectSinceAsync<StatPacket>(cast, p => p.Hp > 100, "the HP she leeched");
            Assert.AreEqual(Math.Min(MostHp, 100 + (int)hit.Damage * WorldData.LeechPercent / 100), healed.Hp);
        }

        [TestMethod]
        public async Task WithoutALeechingCardDealingDamageGivesNoHp()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 59, 61, c => c.Hp = 100);
            await Harness.GiveBuffAsync(player, WorldData.NoRestCard, 600);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);

            var (_, cast) = await Steps.HitUntilAsync(alice, alice, WorldData.SturdyMonster, hit => hit.Damage != 0);

            Assert.IsTrue(await alice.NoneSinceAsync<StatPacket>(cast, p => p.Hp > 100, TimeSpan.FromSeconds(1)), "no HP from the hit");
        }
    }
}
