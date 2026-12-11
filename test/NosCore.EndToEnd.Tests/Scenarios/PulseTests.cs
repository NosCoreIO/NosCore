//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Player;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    // The client sends a pulse every minute, its tick going up by 60 each time.
    [TestClass]
    public class PulseTests
    {
        [TestMethod]
        public async Task PulsesInStepKeepTheConnection()
        {
            await using var alice = await Harness.EnterAsync("Alice");

            await alice.SendAsync(new PulsePacket { Tick = 60 });
            await alice.SendAsync(new PulsePacket { Tick = 120 });

            Assert.IsFalse(await alice.ClosedWithinAsync(TimeSpan.FromSeconds(1)), "still connected");
            await alice.SendAsync(new ReqInfoPacket { ReqType = ReqInfoType.PlayerInfo, TargetVNum = alice.CharacterId });
            await alice.ExpectAsync<TcInfoPacket>(null, "the server still answers");
        }

        [TestMethod]
        public async Task APulseOutOfStepClosesTheConnection()
        {
            await using var alice = await Harness.EnterAsync("Alice");

            await alice.SendAsync(new PulsePacket { Tick = 60 });
            await alice.SendAsync(new PulsePacket { Tick = 180 });

            Assert.IsTrue(await alice.ClosedWithinAsync(TimeSpan.FromSeconds(5)), "the server closes the connection");
        }
    }
}
