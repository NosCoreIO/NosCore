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
            Assert.AreEqual(1200, await SendAsync(alice, 1200));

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

            await SendAsync(alice, 20000);

            Assert.IsTrue(await alice.ClosedWithinAsync(TimeSpan.FromSeconds(30)), "the server closes the connection");
            await bob.HandledAsync();
        }

        // Stops early once the server has closed the connection.
        private static async Task<int> SendAsync(TestClient client, int packets)
        {
            for (var sent = 0; sent < packets; sent++)
            {
                try
                {
                    await client.SendAsync(new ReqInfoPacket { ReqType = ReqInfoType.PlayerInfo, TargetVNum = client.CharacterId });
                }
                catch (IOException)
                {
                    return sent;
                }
            }

            return packets;
        }
    }
}
