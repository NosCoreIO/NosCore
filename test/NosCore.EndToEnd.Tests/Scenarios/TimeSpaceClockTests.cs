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
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.ClientPackets.Instance;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Portals;
using NosCore.Packets.ServerPackets.TimeSpaces;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class TimeSpaceClockTests
    {
        // The channel whose clock this scenario moves, as the Act 4 scenarios do.
        private const int OwnClock = 1;
        private static readonly TimeSpan SentBack = TimeSpan.FromSeconds(125);
        private const short WayOutX = 30;
        private const short WayOutY = 33;

        [TestMethod]
        public async Task AClockThatRunsOutFailsTheTimeSpaceAsATimeout()
        {
            var player = await Harness.AddPlayerAsync("Tim", WorldData.Meadow, WorldData.SampleTimeSpaceX,
                WorldData.SampleTimeSpaceY + 1);
            await using var tim = Harness.Client(player, channel: OwnClock);
            await tim.EnterWorldAsync(player.Slot);
            var entering = tim.Mark();

            await tim.SendAsync(new TreqPacket
            {
                X = WorldData.SampleTimeSpaceX, Y = WorldData.SampleTimeSpaceY, StartPress = true
            });
            var arrived = await tim.ExpectSinceAsync<AtPacket>(entering, p => p.CharacterId == tim.CharacterId,
                "the character in the first room");
            var waiting = await tim.ExpectSinceAsync<EventPacket>(entering, p => p.Type == EventPacketType.TSTimer,
                "the lobby's clock");
            PacketAssert.AreEqual(new EventPacket
            {
                Type = EventPacketType.TSTimer, State = EventTimerState.Waiting,
                Parameter = waiting.SecondParameter, SecondParameter = waiting.SecondParameter
            }, waiting);
            var monsters = new List<InPacket>();
            while (monsters.Count < 3)
            {
                var seen = monsters.Select(m => m.VisualId).ToHashSet();
                monsters.Add(await tim.ExpectSinceAsync<InPacket>(entering,
                    p => p.VisualType == VisualType.Monster && !seen.Contains(p.VisualId), "a monster of the first room"));
            }

            var (x, y) = (arrived.PositionX, arrived.PositionY);
            var clearing = tim.Mark();
            foreach (var monster in monsters)
            {
                var (nextX, nextY) = ((short)(monster.PositionX - 1), monster.PositionY);
                await Steps.WalkToAsync(tim, x, y, nextX, nextY);
                (x, y) = (nextX, nextY);
                await Steps.KillAsync(tim, monster.VisualId);
            }

            await Steps.WalkToAsync(tim, x, y, WayOutX - 1, WayOutY);
            await tim.ExpectSinceAsync<GpPacket>(clearing, p => p.PortalType == PortalType.Open && !p.IsDisabled, "the way out opened");
            var asking = tim.Mark();
            await tim.SendAsync(new PreqPacket());
            var question = await tim.ExpectSinceAsync<DlgiPacket>(asking, description: "the question whether to start");
            Assert.IsTrue(question.NoPacket is RStartPacket { IsWrittenWithoutHash: true }, "No answers with a bare rstart");
            var starting = tim.Mark();
            await tim.SendAsync(new RStartPacket { Type = RStartPacketType.TimeSpaceInstanceEntry });
            await tim.ExpectSinceAsync<EventPacket>(starting,
                p => p.Type == EventPacketType.TSTimer && p.State == EventTimerState.Running, "the clock started");

            var running = tim.Mark();
            await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.FromMinutes(11));

            var failed = await tim.ExpectSinceAsync<ScoreFailedPacket>(running, description: "the run failing on its clock",
                timeout: TimeSpan.FromSeconds(20));
            PacketAssert.AreEqual(new ScoreFailedPacket { EndState = EndStateType.Timeout }, failed);

            // Every one of these asks the run for its turn while the run is sending him back.
            var closing = tim.Mark();
            var sentBack = Harness.Stack.AdvanceClockAsync(OwnClock, SentBack);
            for (var talk = 0; talk < 2000 && !tim.Since<AtPacket>(closing).Any(); talk++)
            {
                await tim.SendAsync(new NrunPacket
                {
                    Runner = NrunRunnerType.FinishedTSDialog, Type = 0, VisualType = VisualType.Player, VisualId = tim.CharacterId
                });
            }

            await sentBack;
            await tim.ExpectSinceAsync<AtPacket>(closing, p => p.CharacterId == tim.CharacterId && p.MapId == WorldData.Meadow,
                "back on the meadow without the run freezing");
        }

    }
}
