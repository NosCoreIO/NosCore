//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Player;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class PacketLimitTests
    {
        [TestMethod]
        public async Task TwoMinutesOfPlayArrivingAtOnceAreAllHandled()
        {
            await using var alice = await Harness.EnterAsync("Alice");

            var mark = alice.Mark();
            for (var sent = 0; sent < 1200; sent++)
            {
                await alice.SendAsync(new ReqInfoPacket { ReqType = ReqInfoType.PlayerInfo, TargetVNum = alice.CharacterId });
            }

            var waited = Stopwatch.StartNew();
            while (alice.Since<TcInfoPacket>(mark).Count() < 1200 && waited.Elapsed < TestClient.DefaultTimeout)
            {
                await Task.Delay(50);
            }

            Assert.AreEqual(1200, alice.Since<TcInfoPacket>(mark).Count(), "an answer to every packet");
        }

        [TestMethod]
        public async Task AFloodIsDisconnectedAndNobodyElseIs()
        {
            await using var alice = await Harness.EnterAsync("Alice");
            await using var bob = await Harness.EnterAsync("Bob");

            Assert.IsTrue(await FloodUntilClosedAsync(alice, TimeSpan.FromSeconds(60)), "the server closes the connection");
            await bob.HandledAsync();
        }

        private static async Task<bool> FloodUntilClosedAsync(TestClient client, TimeSpan limit)
        {
            var flooding = Stopwatch.StartNew();
            while (flooding.Elapsed < limit)
            {
                try
                {
                    await client.SendAsync(new CClosePacket());
                }
                catch (IOException)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
