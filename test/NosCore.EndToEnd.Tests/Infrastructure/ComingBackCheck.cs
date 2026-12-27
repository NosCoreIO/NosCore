//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Packets.Interfaces;
using NosCore.Shared.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.ServerPackets.Map;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Miniland;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Portals;
using NosCore.Packets.ServerPackets.Quicklist;
using NosCore.Packets.ServerPackets.Relations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;

namespace NosCore.EndToEnd.Tests.Infrastructure
{
    // After every scenario its players log in again, and their windows must show what they showed before. A difference is
    // a window nobody refreshed while they played, or something that was not stored.
    [TestClass]
    public static class ComingBackCheck
    {
        // What a login sends that is not a window of the player's own state.
        private static readonly HashSet<Type> NotCompared =
        [
            // Moments: a line, an animation, a clock.
            typeof(SayPacket), typeof(SayiPacket), typeof(Sayi2Packet), typeof(MsgiPacket), typeof(EffectPacket), typeof(SuPacket),
            typeof(CtPacket), typeof(NowTimePacket), typeof(VbPacket),
            // The character screen.
            typeof(ClistStartPacket), typeof(ClistPacket), typeof(ClistEndPacket), typeof(OkPacket),
            // The map the player stands on, and what else is there.
            typeof(CInfoPacket), typeof(CMapPacket), typeof(MapOutPacket), typeof(AtPacket), typeof(InPacket), typeof(MovePacket),
            typeof(GpPacket), typeof(MlinfoPacket), typeof(MlobjlstPacket), typeof(CtlPacket), typeof(RsfpPacket),
            // Answers to a request, and lists the client asks for again itself.
            typeof(TcInfoPacket), typeof(StPacket), typeof(NpInfoPacket), typeof(GhisPacket),
            // Letters and parcels come one at a time, and what the player did with them is not said again.
            typeof(PostPacket), typeof(ParcelPacket),
            // Other players: which friends and family members are online, the bars of the party, and the rankings.
            typeof(FinitPacket), typeof(FinfoPacket), typeof(GconPacket), typeof(PstPacket),
            typeof(ClinitPacket), typeof(FlinitPacket), typeof(KdlinitPacket),
            // The family's windows come by way of the master, and a change may still be on its way to a player who leaves.
            typeof(GidxPacket), typeof(GInfoPacket), typeof(FmiPacket), typeof(FmpPacket), typeof(GmbrPacket), typeof(GmsgPacket), typeof(GexpPacket),
            // The quick bar changes a cell at a time, by qset.
            typeof(QSlotPacket),
        ];

        // What a mount or a specialist card changes, both of which end with the logout.
        private static readonly HashSet<Type> OfATransformation =
        [
            .. NotCompared, typeof(CModePacket), typeof(CondPacket), typeof(LevPacket), typeof(SkiPacket), typeof(ScPacket),
            typeof(StatPacket), typeof(PetskiPacket),
        ];

        private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(200);

        private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(2);

        private static readonly ConcurrentQueue<Departure> Departures = new();

        // What a scenario set off just before its end, such as a prize, may still be coming in window by window.
        public static async Task LeavingAsync(TestClient client, byte slot)
        {
            var shown = Windows(client);
            for (var waited = TimeSpan.Zero; waited < LongestWait; waited += Quiet)
            {
                await Task.Delay(Quiet);
                var now = Windows(client);
                if (now == shown && !APetIsAboutToLoseLoyalty(client.Received))
                {
                    break;
                }

                shown = now;
            }

            Departures.Enqueue(new Departure(client, slot, client.CharacterId, client.Received));
        }

        // A pet that starts to fight loses loyalty on a later step of its map, not with the blow itself.
        private static bool APetIsAboutToLoseLoyalty(IReadOnlyList<IPacket> received)
        {
            var fighting = received.OfType<SuPacket>()
                .SelectMany(hit => new[] { (hit.VisualType, hit.VisualId), (hit.TargetVisualType, hit.TargetId) })
                .Where(side => side.Item1 == VisualType.Npc)
                .Select(side => side.Item2)
                .ToHashSet();
            return received.OfType<ScpPacket>()
                .GroupBy(pet => pet.TransportId)
                .Any(pet => fighting.Contains(pet.Key) && pet.All(sheet => sheet.Loyalty >= pet.First().Loyalty));
        }

        private static int Windows(TestClient client) => client.Received.Count(packet => !NotCompared.Contains(packet.GetType()));

        [GlobalTestCleanup]
        public static async Task EveryoneComesBackToTheSameWindowsAsync(TestContext scenario)
        {
            var departures = new List<Departure>();
            while (Departures.TryDequeue(out var departure))
            {
                departures.Add(departure);
            }

            if (scenario.CurrentTestOutcome != UnitTestOutcome.Passed)
            {
                return;
            }

            // Whoever left more than once is compared with the last time.
            var differences = await Task.WhenAll(departures.GroupBy(d => d.CharacterId).Select(d => CompareAsync(d.Last())));
            var found = differences.SelectMany(d => d).ToList();
            if (found.Count > 0)
            {
                Assert.Fail($"After logging in again the client shows something else:{Environment.NewLine}{string.Join(Environment.NewLine, found)}");
            }
        }

        private static async Task<IReadOnlyList<string>> CompareAsync(Departure departure)
        {
            await using var back = await Harness.ComeBackAsync(departure.Client.Again, client => client.EnterWorldAsync(departure.Slot));
            await back.HandledAsync();
            var played = ClientScreen.Of(departure.Received, departure.CharacterId);
            return played.DifferencesFrom(ClientScreen.Of(back.Received, departure.CharacterId),
                played.IsTransformed ? OfATransformation : NotCompared);
        }

        private sealed record Departure(TestClient Client, byte Slot, long CharacterId, IReadOnlyList<IPacket> Received);
    }
}
