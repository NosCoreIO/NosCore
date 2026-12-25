//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Event;
using NosCore.Data.EventPackets;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using EventPacket = NosCore.Data.CommandPackets.EventPacket;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    // Two players who say yes to the Bushi King Defence raid land on a side each; once the wait is over the kings
    // stand, the soldiers march, and a player strikes one of the other side's.
    [TestClass]
    public class BushiKingDefenceTests
    {
        private const int Channel = ArenaTests.OwnClock;
        private const short LaneSide = 34;
        private const int Reach = 5;
        private static readonly TimeSpan SignUp = TimeSpan.FromSeconds(29);
        private static readonly TimeSpan Wait = TimeSpan.FromSeconds(35);
        private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

        [TestMethod]
        public async Task TwoPlayersOneOfWhomReconnectedLandOnASideEachAndStrikeTheOthersSoldiers()
        {
            var first = await Harness.AddPlayerAsync("Defender", authority: AuthorityType.GameMaster);
            var second = await Harness.AddPlayerAsync("Attacker");
            await using var one = Harness.Client(first, channel: Channel);
            await using var before = Harness.Client(second, channel: Channel);
            await one.EnterWorldAsync(first.Slot);
            await before.EnterWorldAsync(second.Slot);
            var clients = new[] { one, before };
            var started = clients.Select(client => client.Mark()).ToArray();
            await one.SendAsync(new EventPacket { EventType = EventType.BushiKingDefence });
            for (var i = 0; i < clients.Length; i++)
            {
                await clients[i].ExpectSinceAsync<QnamliPacket>(started[i],
                    q => q.Question == Game18NConstString.WantToJoinTheBushiKingDefenceRaid, "the question");
                await clients[i].SendAsync(new BushiKingJoinPacket());
                await clients[i].ExpectSinceAsync<BSInfoPacket>(started[i], null, "the wait window");
            }

            await before.HandledAsync();
            await before.LoseConnectionAsync();
            await using var other = await Harness.ComeBackAsync(second, Channel);
            (clients[1], started[1]) = (other, 0);
            await Harness.Stack.AdvanceClockAsync(Channel, SignUp + Second);
            var arrivals = new List<(int X, int Y)>();
            for (var i = 0; i < clients.Length; i++)
            {
                var at = await clients[i].ExpectSinceAsync<AtPacket>(started[i], p => p.MapId == WorldData.BushiField,
                    "the player on the field", TimeSpan.FromSeconds(20));
                arrivals.Add((at.PositionX, at.PositionY));
            }

            CollectionAssert.AreEquivalent(new[] { (35, 13), (38, 59) }, arrivals);
            var side = arrivals.IndexOf((35, 13));
            var red = clients[side];
            await Harness.Stack.AdvanceClockAsync(Channel, Wait - Second);
            for (var late = 0; late < 30 && await red.NoneSinceAsync<ToriaOpenPacket>(started[side], null, TimeSpan.FromMilliseconds(500)); late++)
            {
                await Harness.Stack.AdvanceClockAsync(Channel, Second);
            }

            await red.ExpectSinceAsync<ToriaOpenPacket>(started[side], null, "the attack button");
            await red.ExpectSinceAsync<TorisOpenPacket>(started[side], null, "the skill button");
            Assert.AreEqual(2, red.Since<InPacket>(started[side]).Count(p => p.VNum == WorldData.BushiKing.ToString()), "both kings");

            await Steps.WalkToAsync(red, 35, 13, 35, LaneSide);
            var struck = red.Mark();
            SuPacket? strike = null;
            for (var passed = 0; passed < 60 && strike == null; passed++)
            {
                await Harness.Stack.AdvanceClockAsync(Channel, Second);
                await Task.Delay(300);
                if (NearestEnemy(red, started[side]) is not { } soldier)
                {
                    continue;
                }

                await red.SendAsync(new ToriaPacket { TargetVisualType = VisualType.Monster, TargetId = soldier });
                strike = await red.WaitSinceAsync<SuPacket>(struck,
                    p => p.VisualType == VisualType.Player && p.TargetVisualType == VisualType.Monster, TimeSpan.FromMilliseconds(500));
            }

            Assert.IsNotNull(strike, "a strike on a soldier of the other side");
            Assert.AreEqual((192u, (byte)64), (strike.Damage, strike.HpPercentage));
            await red.ExpectSinceAsync<ToriaClosePacket>(struck, null, "the attack button shut");
            await red.ExpectSinceAsync<ToriaOpenPacket>(struck, null, "the attack button open again");
        }

        // A soldier of the blue side within reach, by where it was last seen.
        private static long? NearestEnemy(TestClient red, int since)
        {
            var at = new Dictionary<long, (int X, int Y)>();
            foreach (var packet in red.Since(since))
            {
                switch (packet)
                {
                    case InPacket { VisualType: VisualType.Monster } arrived when arrived.VNum == WorldData.BlueSoldier.ToString():
                        at[arrived.VisualId] = (arrived.PositionX, arrived.PositionY);
                        break;
                    case MovePacket { VisualType: VisualType.Monster } moved when at.ContainsKey(moved.VisualEntityId):
                        at[moved.VisualEntityId] = (moved.MapX, moved.MapY);
                        break;
                    case OutPacket { VisualType: VisualType.Monster } left:
                        at.Remove(left.VisualId);
                        break;
                }
            }

            return at.Where(soldier => Math.Abs(soldier.Value.X - 35) + Math.Abs(soldier.Value.Y - LaneSide) <= Reach)
                .Select(soldier => (long?)soldier.Key).FirstOrDefault();
        }
    }
}
