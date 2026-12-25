//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Event;
using NosCore.Data.EventPackets;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using EventPacket = NosCore.Data.CommandPackets.EventPacket;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    // Two players who say yes to the Dodge Meteor raid are taken to its map; once the wait is over meteors
    // appear, each casts, bursts and is gone.
    [TestClass]
    public class DodgeMeteorTests
    {
        private const int Channel = ArenaTests.OwnClock;
        private static readonly TimeSpan SignUp = TimeSpan.FromSeconds(29);
        private static readonly TimeSpan Wait = TimeSpan.FromSeconds(35);
        private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

        [TestMethod]
        public async Task TwoPlayersOneOfWhomReconnectedAreTakenToTheMapWhereMeteorsFallAndBurst()
        {
            var first = await Harness.AddPlayerAsync("Dodger", authority: AuthorityType.GameMaster);
            var second = await Harness.AddPlayerAsync("Runner");
            await using var one = Harness.Client(first, channel: Channel);
            await using var before = Harness.Client(second, channel: Channel);
            await one.EnterWorldAsync(first.Slot);
            await before.EnterWorldAsync(second.Slot);
            var clients = new[] { one, before };
            var started = clients.Select(client => client.Mark()).ToArray();
            await one.SendAsync(new EventPacket { EventType = EventType.DodgeMeteor });
            for (var i = 0; i < clients.Length; i++)
            {
                await clients[i].ExpectSinceAsync<QnamliPacket>(started[i],
                    q => q.Question == Game18NConstString.WantToJoinTheDodgeMeteorRaid, "the question");
                await clients[i].SendAsync(new DodgeMeteorJoinPacket());
                await clients[i].ExpectSinceAsync<BSInfoPacket>(started[i], null, "the wait window");
            }

            await before.HandledAsync();
            await before.LoseConnectionAsync();
            await using var other = await Harness.ComeBackAsync(second, Channel);
            (clients[1], started[1]) = (other, 0);
            await Harness.Stack.AdvanceClockAsync(Channel, SignUp + Second);
            for (var i = 0; i < clients.Length; i++)
            {
                await clients[i].ExpectSinceAsync<AtPacket>(started[i], p => p.MapId == WorldData.MeteorField,
                    "the player on the raid's map", TimeSpan.FromSeconds(20));
            }

            await Harness.Stack.AdvanceClockAsync(Channel, Wait - Second);
            for (var late = 0; late < 30 && await one.NoneSinceAsync<InPacket>(started[0], IsMeteor, TimeSpan.FromMilliseconds(500)); late++)
            {
                await Harness.Stack.AdvanceClockAsync(Channel, Second);
            }

            var wave = one.Since<InPacket>(started[0]).Where(IsMeteor).Take(16).ToList();
            Assert.AreEqual((12, 4), (wave.Count(p => p.VNum == WorldData.Meteor.ToString()),
                wave.Count(p => p.VNum == WorldData.HeavyMeteor.ToString())));
            foreach (var meteor in wave)
            {
                await one.ExpectSinceAsync<SuPacket>(started[0], p => p.VisualType == VisualType.Monster && p.VisualId == meteor.VisualId
                    && p.TargetId == meteor.VisualId, "the meteor's burst");
                await one.ExpectSinceAsync<DiePacket>(started[0], p => p.VisualId == meteor.VisualId, "the meteor gone");
                var lines = one.Since(started[0]).ToList();
                var cast = lines.FindIndex(p => p is CtPacket { VisualType: VisualType.Monster } ct && ct.VisualId == meteor.VisualId);
                Assert.IsTrue(cast >= 0 && cast < lines.FindIndex(p => p is SuPacket { VisualType: VisualType.Monster } su
                    && su.VisualId == meteor.VisualId), "the cast comes before the burst");
            }
        }

        private static bool IsMeteor(InPacket arrived) => arrived.VisualType == VisualType.Monster
            && (arrived.VNum == WorldData.Meteor.ToString() || arrived.VNum == WorldData.HeavyMeteor.ToString());
    }
}
