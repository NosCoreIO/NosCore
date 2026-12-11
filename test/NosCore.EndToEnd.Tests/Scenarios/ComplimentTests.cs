//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class ComplimentTests
    {
        // The channel whose clock these scenarios move past the hour a player waits after connecting.
        private const int OwnClock = 1;
        private const byte LeaderLevel = 31;

        private static async Task<TestClient> LeaderAsync(string name, byte level = LeaderLevel) =>
            await Harness.EnterAsync(name, configure: c => c.Level = level, channel: OwnClock);

        [TestMethod]
        public async Task ACommendationReachesBothPlayersAndIsKept()
        {
            var alicePlayer = await Harness.AddPlayerAsync("Alice", configure: c => c.Level = LeaderLevel);
            await using var alice = Harness.Client(alicePlayer, channel: OwnClock);
            await alice.EnterWorldAsync(alicePlayer.Slot);
            var bobPlayer = await Harness.AddPlayerAsync("Bob");
            await using (var bob = Harness.Client(bobPlayer, channel: OwnClock))
            {
                await bob.EnterWorldAsync(bobPlayer.Slot);
                await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.FromMinutes(61));

                await alice.SendAsync(new ComplPacket { CharacterId = bob.CharacterId });

                PacketAssert.AreEqual(new Sayi2Packet
                {
                    VisualType = VisualType.Player, VisualId = alice.CharacterId, Type = SayColorType.Green,
                    Message = Game18NConstString.HaveCommendedPercentZero, ArgumentType = 1, Game18NArguments = { bobPlayer.Name }
                }, await alice.ExpectAsync<Sayi2Packet>(p => p.Message == Game18NConstString.HaveCommendedPercentZero));
                PacketAssert.AreEqual(new Sayi2Packet
                {
                    VisualType = VisualType.Player, VisualId = bob.CharacterId, Type = SayColorType.Green,
                    Message = Game18NConstString.HaveBeenCommendedByPercentZero, ArgumentType = 1, Game18NArguments = { alicePlayer.Name }
                }, await bob.ExpectAsync<Sayi2Packet>(p => p.Message == Game18NConstString.HaveBeenCommendedByPercentZero));

                await alice.SendAsync(new ReqInfoPacket { ReqType = ReqInfoType.PlayerInfo, TargetVNum = bob.CharacterId });
                Assert.AreEqual(1, (await alice.ExpectAsync<TcInfoPacket>(p => p.Name == bobPlayer.Name, "Bob's card")).Compliments);
            }

            var saved = 0;
            for (var tries = 0; tries < 50 && saved == 0; tries++)
            {
                await Task.Delay(200);
                saved = (await Harness.StoredAsync(bobPlayer.CharacterId)).Compliment;
            }
            Assert.AreEqual(1, saved, "the commendation is saved with the character");
        }

        [TestMethod]
        public async Task AnAccountCommendsOnceADay()
        {
            await using var alice = await LeaderAsync("Alice");
            await using var bob = await Harness.EnterAsync("Bob", channel: OwnClock);
            await using var carol = await Harness.EnterAsync("Carol", channel: OwnClock);
            await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.FromMinutes(61));
            await alice.SendAsync(new ComplPacket { CharacterId = bob.CharacterId });
            await alice.ExpectAsync<Sayi2Packet>(p => p.Message == Game18NConstString.HaveCommendedPercentZero, "the first commendation");
            var again = carol.Mark();

            await alice.SendAsync(new ComplPacket { CharacterId = carol.CharacterId });

            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player, VisualId = alice.CharacterId, Type = SayColorType.Red,
                Message = Game18NConstString.CanOnlyLeadOncePerDayAndAccount
            }, await alice.ExpectAsync<SayiPacket>(p => p.Message == Game18NConstString.CanOnlyLeadOncePerDayAndAccount));
            Assert.IsTrue(await carol.NoneSinceAsync<Sayi2Packet>(again, null, TimeSpan.FromSeconds(1)), "Carol is not commended");
        }

        [TestMethod]
        public async Task APlayerOfLevelThirtyCannotCommend()
        {
            await using var alice = await LeaderAsync("Alice", level: LeaderLevel - 1);
            await using var bob = await Harness.EnterAsync("Bob", channel: OwnClock);
            await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.FromMinutes(61));
            var sent = bob.Mark();

            await alice.SendAsync(new ComplPacket { CharacterId = bob.CharacterId });

            await alice.ExpectAsync<SayiPacket>(p => p.Message == Game18NConstString.OnlyPlayersAboveLevelThirtyLead, "the level refusal");
            Assert.IsTrue(await bob.NoneSinceAsync<Sayi2Packet>(sent, null, TimeSpan.FromSeconds(1)), "Bob is not commended");
        }

        [TestMethod]
        public async Task APlayerWaitsAnHourAfterConnectingBeforeCommending()
        {
            await using var alice = await LeaderAsync("Alice");
            await using var bob = await Harness.EnterAsync("Bob", channel: OwnClock);
            await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.FromMinutes(20));

            await alice.SendAsync(new ComplPacket { CharacterId = bob.CharacterId });

            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player, VisualId = alice.CharacterId, Type = SayColorType.Red,
                Message = Game18NConstString.CantCommendNow, ArgumentType = 4, Game18NArguments = { 40 }
            }, await alice.ExpectAsync<SayiPacket>(p => p.Message == Game18NConstString.CantCommendNow));
        }
    }
}
