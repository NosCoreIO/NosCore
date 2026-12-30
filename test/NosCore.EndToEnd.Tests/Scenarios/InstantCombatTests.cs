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
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.Specialists;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using EventPacket = NosCore.Data.CommandPackets.EventPacket;
using GuriPacket = NosCore.Packets.ClientPackets.UI.GuriPacket;
using ServerEventPacket = NosCore.Packets.ServerPackets.Event.EventPacket;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    // An Instant Combat asks everyone whether they join; those who accept are taken to the arena
    // when the sign-up closes, the others are told it went ahead without them.
    [TestClass]
    public class InstantCombatTests
    {
        private const int Channel = 1;
        private static readonly TimeSpan SignUp = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan FirstWave = TimeSpan.FromSeconds(24);

        // What the client sends when the question is accepted.
        private static readonly GuriPacket Accept = new() { Type = GuriPacketType.EventInWaiting };

        private static readonly RequestNpcPacket TalkToTheBroker = new() { Type = VisualType.Npc, TargetId = WorldData.Broker };

        private static async Task<TestClient> AskedToJoinAsync(string name)
        {
            var player = await Harness.AddPlayerAsync(name, authority: AuthorityType.GameMaster);
            var client = Harness.Client(player, channel: Channel);
            try
            {
                await client.EnterWorldAsync(player.Slot);
                var started = client.Mark();
                await client.SendAsync(new EventPacket { EventType = EventType.InstantCombat });
                await client.ExpectSinceAsync<MsgiPacket>(started, m => m.Message == Game18NConstString.InstantCombatStarted,
                    "the combat announced");
                return client;
            }
            catch
            {
                await client.DisposeAsync();
                throw;
            }
        }

        private static async Task AcceptAsync(TestClient client)
        {
            await client.SendAsync(Accept);
            // A session's packets are handled in order, so once the broker answers the acceptance is in.
            var talked = client.Mark();
            await client.SendAsync(TalkToTheBroker);
            await client.ExpectSinceAsync<NpcReqPacket>(talked, p => p.TargetId == WorldData.Broker, "the broker's answer");
        }

        [TestMethod]
        public async Task APlayerWhoAcceptsIsTakenToTheArenaWhenTheSignUpCloses()
        {
            await using var client = await AskedToJoinAsync("Joiner");

            await AcceptAsync(client);
            var closed = client.Mark();
            await Harness.Stack.AdvanceClockAsync(Channel, SignUp + TimeSpan.FromSeconds(1));

            await client.ExpectSinceAsync<AtPacket>(closed, p => p.MapId == WorldData.InstantCombatArena, "the player in the arena",
                TimeSpan.FromSeconds(20));
        }

        [TestMethod]
        public async Task APlayerWhoDoesNotAnswerStaysWhereTheyAre()
        {
            await using var client = await AskedToJoinAsync("Bystander");

            var closed = client.Mark();
            await Harness.Stack.AdvanceClockAsync(Channel, SignUp + TimeSpan.FromSeconds(1));

            await client.ExpectSinceAsync<EsfPacket>(closed, null, "told the combat went ahead without them", TimeSpan.FromSeconds(20));
            Assert.IsTrue(await client.NoneSinceAsync<AtPacket>(closed, null, TimeSpan.FromSeconds(2)), "the player stays on their map");
        }

        [TestMethod]
        public async Task APlayerAloneInTheArenaIsSentBackAndToldThereAreTooFewPlayers()
        {
            await using var client = await AskedToJoinAsync("Loner");
            await AcceptAsync(client);
            var closed = client.Mark();
            await Harness.Stack.AdvanceClockAsync(Channel, SignUp + TimeSpan.FromSeconds(1));
            await client.ExpectSinceAsync<AtPacket>(closed, p => p.MapId == WorldData.InstantCombatArena, "the player in the arena",
                TimeSpan.FromSeconds(20));

            static bool IsCalledOff(MsgiPacket p) => p.Message == Game18NConstString.NotEnoughPlayerToPlay;
            var entered = client.Mark();
            for (var second = 0; second < 30 && await client.NoneSinceAsync<MsgiPacket>(entered, IsCalledOff, TimeSpan.FromMilliseconds(500)); second++)
            {
                await Harness.Stack.AdvanceClockAsync(Channel, TimeSpan.FromSeconds(1));
            }

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.NotEnoughPlayerToPlay },
                await client.ExpectSinceAsync<MsgiPacket>(entered, IsCalledOff, "told there are too few players"));
            await client.ExpectSinceAsync<AtPacket>(entered, p => p.MapId == WorldData.Town, "back in town");
        }

        private static async Task<InPacket> WaitForFirstWaveAsync(TestClient client, int beforeFirstWave)
        {
            // The arena's script starts once the player has finished entering, after the packets the client
            // sees, so the last second is stepped until the wave lands rather than assumed to be enough.
            static bool IsFirstWave(InPacket p) => p.VisualType == VisualType.Monster && p.VNum == WorldData.InstantCombatWaveVNum.ToString();
            await Harness.Stack.AdvanceClockAsync(Channel, FirstWave - TimeSpan.FromSeconds(1));
            for (var late = 0; late < 30 && await client.NoneSinceAsync<InPacket>(beforeFirstWave, IsFirstWave, TimeSpan.FromMilliseconds(500)); late++)
            {
                await Harness.Stack.AdvanceClockAsync(Channel, TimeSpan.FromSeconds(1));
            }

            return await client.ExpectSinceAsync<InPacket>(beforeFirstWave, IsFirstWave, "the first wave");
        }

        [TestMethod]
        public async Task WinnersAreToldOnlyOfTheAdditionalSpecialistPointsTheyReceive()
        {
            const int limit = 1_000_000;
            await using var nearly = await Harness.EnterAsync("Nearly", configure: c => c.SpAdditionPoint = limit - 10, channel: Channel);
            await using var full = await Harness.EnterAsync("Full", configure: c => c.SpAdditionPoint = limit, channel: Channel);
            await using var fighter = await AskedToJoinAsync("Fighter");
            foreach (var player in new[] { fighter, nearly, full })
            {
                await AcceptAsync(player);
            }

            await Harness.Stack.AdvanceClockAsync(Channel, SignUp + TimeSpan.FromSeconds(1));
            var arrived = await fighter.ExpectSinceAsync<AtPacket>(0, p => p.MapId == WorldData.InstantCombatArena, "in the arena");
            foreach (var player in new[] { nearly, full })
            {
                await player.ExpectSinceAsync<AtPacket>(0, p => p.MapId == WorldData.InstantCombatArena, "in the arena");
            }

            var before = fighter.Mark();
            await WaitForFirstWaveAsync(fighter, before);
            await Harness.Stack.AdvanceClockAsync(Channel, TimeSpan.FromMinutes(11));
            var (x, y) = (arrived.PositionX, arrived.PositionY);
            var killed = new HashSet<long>();
            while (killed.Count < 5)
            {
                var monster = await fighter.ExpectSinceAsync<InPacket>(before, p => p.VisualType == VisualType.Monster
                    && p.VNum == WorldData.InstantCombatWaveVNum.ToString() && !killed.Contains(p.VisualId), "the next wave");
                await Steps.WalkToAsync(fighter, x, y, monster.PositionX, monster.PositionY);
                (x, y) = (monster.PositionX, monster.PositionY);
                var (_, cast) = await Steps.KillAsync(fighter, monster.VisualId);
                killed.Add(monster.VisualId);
                if (killed.Count < 5)
                {
                    await fighter.ExpectSinceAsync<SkillResetPacket>(cast, p => p.CastId == 0, "the skill ready again");
                }
            }

            foreach (var player in new[] { nearly, full })
            {
                await player.ExpectSinceAsync<MsgiPacket>(0, p => p.Message == Game18NConstString.InstantCombatSuccess, "the fight won");
                await player.ExpectSinceAsync<SpPacket>(0, p => p.AdditionalPoint == limit, "the additional bar at its limit");
            }

            static bool Points(SayiPacket line) => line.Message == Game18NConstString.VictoryReceivedAdditionalSP;
            var gained = await nearly.ExpectSinceAsync<SayiPacket>(0, Points, "the ten points received");
            Assert.AreEqual(10L, gained.Game18NArguments[0]);
            Assert.IsTrue(await full.NoneSinceAsync<SayiPacket>(0, Points, TimeSpan.FromSeconds(1)), "the full bar earned no points");
        }

        // The fight runs on the channel's clock: the first wave lands 24 s after the arena is entered and
        // the fight ends 15 minutes after that.
        [TestMethod]
        public async Task ASignedUpPlayerFightsTheWavesGetsThePrizeInTheBagAndIsSentBackWhenTimeRunsOut()
        {
            await using var second = await Harness.EnterAsync("Second", channel: Channel);
            await using var third = await Harness.EnterAsync("Third", channel: Channel);
            await using var client = await AskedToJoinAsync("Fighter");
            foreach (var player in new[] { client, second, third })
            {
                await AcceptAsync(player);
            }

            var closed = client.Mark();
            await Harness.Stack.AdvanceClockAsync(Channel, SignUp + TimeSpan.FromSeconds(1));
            var arrived = await client.ExpectSinceAsync<AtPacket>(closed, p => p.MapId == WorldData.InstantCombatArena, "the player in the arena",
                TimeSpan.FromSeconds(20));
            foreach (var other in new[] { second, third })
            {
                await other.ExpectSinceAsync<AtPacket>(0, p => p.MapId == WorldData.InstantCombatArena, "the others in the arena");
            }

            var signedUpAt = await client.ExpectSinceAsync<AtPacket>(0, p => p.MapId == WorldData.Town, "where the player signed up");

            var beforeFirstWave = client.Mark();
            var wave = await WaitForFirstWaveAsync(client, beforeFirstWave);
            await client.ExpectSinceAsync<MsgiPacket>(beforeFirstWave, p => p.Message == Game18NConstString.MonsterHaveAppeared);
            Assert.AreEqual(2, client.Since<MsgiPacket>(beforeFirstWave).Count(p => p.Message == Game18NConstString.MonstersAreApproaching),
                "the horde is announced twice before it lands");

            // Only a player who has hit a monster of the wave earns its prize.
            await Steps.WalkToAsync(client, arrived.PositionX, arrived.PositionY, wave.PositionX, wave.PositionY);
            await Steps.HitUntilAsync(client, client, wave.VisualId, hit => hit.Damage > 0);
            // The hit is visible before the kill is processed. Keep it in the first wave when the clock jumps.
            await client.HandledAsync();

            var beforePrize = client.Mark();
            await Harness.Stack.AdvanceClockAsync(Channel, TimeSpan.FromSeconds(130));
            PacketAssert.AreEqual(new MsgiPacket
            {
                Type = MessageType.Default,
                Message = Game18NConstString.MonsterWillAppearsInSeconds,
                ArgumentType = 4,
                Game18NArguments = { 40 },
            }, await client.ExpectSinceAsync<MsgiPacket>(beforePrize, p => p.Message == Game18NConstString.MonsterWillAppearsInSeconds));
            await client.ExpectSinceAsync<IvnPacket>(beforePrize, p => p.IvnSubPackets?.Any(i =>
                i.VNum == WorldData.InstantCombatPrize && i.RareAmount == WorldData.InstantCombatPrizeAmount) == true, "the prize in the bag");
            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = client.CharacterId,
                Type = SayColorType.Green,
                Message = Game18NConstString.ReceivedThisItem,
                ArgumentType = 2,
                Game18NArguments = { WorldData.InstantCombatPrize, WorldData.InstantCombatPrizeAmount },
            }, await client.ExpectSinceAsync<SayiPacket>(beforePrize, p => p.Message == Game18NConstString.ReceivedThisItem));

            var beforeEnd = client.Mark();
            await Harness.Stack.AdvanceClockAsync(Channel, TimeSpan.FromSeconds(770));
            await client.ExpectSinceAsync<MsgiPacket>(beforeEnd, p => p.Message == Game18NConstString.InstantCombatThirtySecondsRemaining,
                timeout: TimeSpan.FromSeconds(10));
            CollectionAssert.AreEqual(new long[] { 12, 10, 5, 4, 3, 2, 1 }, client.Since<MsgiPacket>(beforePrize)
                .Where(p => p.Message == Game18NConstString.BattleEndInMinutes)
                .Select(p => Convert.ToInt64(p.Game18NArguments.First())).ToArray(), "the minutes left");
            PacketAssert.AreEqual(new ServerEventPacket { Type = EventPacketType.ClearTimeSpaceUI },
                await client.ExpectSinceAsync<ServerEventPacket>(beforeEnd, p => p.Type == EventPacketType.ClearTimeSpaceUI));
            var back = await client.ExpectSinceAsync<AtPacket>(beforeEnd, p => p.MapId == WorldData.Town, "back in town");
            Assert.AreEqual((signedUpAt.PositionX, signedUpAt.PositionY), (back.PositionX, back.PositionY), "where the player signed up");
            PacketAssert.AreEqual(new MsgiPacket
            {
                Type = MessageType.Default,
                Message = Game18NConstString.InstantCombatOver,
                ArgumentType = 11,
                Game18NArguments = { (int)Game18NConstString.TimeLimitExceeded },
            }, await client.ExpectSinceAsync<MsgiPacket>(beforeEnd, p => p.Message == Game18NConstString.InstantCombatOver));
        }
    }
}
