//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class ArenaTests
    {
        private const long Fee = 500;

        // Entering the world counts as arriving through a portal, and the arena master sends nobody who
        // arrived in the last few seconds, so these scenarios move their channel's clock past that.
        private const int OwnClock = 1;
        private static readonly TimeSpan JustArrived = TimeSpan.FromSeconds(5);

        private static readonly RequestNpcPacket TalkToTheArenaMaster = new() { Type = VisualType.Npc, TargetId = WorldData.ArenaMaster };

        private static readonly NrunPacket GoToTheArena = new()
        {
            Runner = NrunRunnerType.GoToArena, Type = 0, VisualType = VisualType.Npc, VisualId = WorldData.ArenaMaster
        };

        private static async Task<TestClient> ByTheArenaMasterAsync(string name, long gold)
        {
            var client = await Harness.EnterAsync(name, WorldData.Town, WorldData.ArenaMasterX, (short)(WorldData.ArenaMasterY + 1),
                c => c.Gold = gold, OwnClock);
            await Harness.Stack.AdvanceClockAsync(OwnClock, JustArrived);
            return client;
        }

        private static async Task<QnaiPacket> AskToGoAsync(TestClient client)
        {
            var talking = client.Mark();
            await client.SendAsync(TalkToTheArenaMaster);
            await client.ExpectSinceAsync<NpcReqPacket>(talking, p => p.TargetId == WorldData.ArenaMaster, "the arena master's dialog");
            var asking = client.Mark();
            await client.SendAsync(GoToTheArena);
            return await client.ExpectSinceAsync<QnaiPacket>(asking, null, "the entry fee question");
        }

        [TestMethod]
        public async Task TheArenaMasterAsksBeforeTakingTheFee()
        {
            await using var alice = await ByTheArenaMasterAsync("Alice", 10_000);
            var asking = alice.Mark();

            var question = await AskToGoAsync(alice);

            PacketAssert.AreEqual(new QnaiPacket
            {
                YesPacket = new NrunPacket
                {
                    Runner = NrunRunnerType.GoToArena, Type = 0, VisualType = VisualType.Npc, VisualId = WorldData.ArenaMaster,
                    Unknown4 = 1,
                },
                Question = Game18NConstString.GoldRequiredToEnterQuestion,
                ArgumentType = 4,
                Game18NArguments = { Fee },
            }, question);
            Assert.IsTrue(await alice.NoneSinceAsync<GoldPacket>(asking, null, TimeSpan.FromSeconds(1)), "gold was taken before the answer");
            Assert.IsTrue(await alice.NoneSinceAsync<CMapPacket>(asking, null, TimeSpan.Zero), "the character left before the answer");
        }

        [TestMethod]
        public async Task SayingYesTakesTheFeeAndEntersTheArena()
        {
            const long gold = 10_000;
            await using var bob = await ByTheArenaMasterAsync("Bob", gold);
            var question = await AskToGoAsync(bob);
            var answered = bob.Mark();

            await bob.SendAsync(question.YesPacket ?? throw new AssertFailedException("the question carries no answer"));

            PacketAssert.AreEqual(new GoldPacket { Gold = gold - Fee },
                await bob.ExpectSinceAsync<GoldPacket>(answered, null, "the fee taken"));
            await bob.ExpectSinceAsync<CMapPacket>(answered, p => p.Id == WorldData.IndividualArena, "the arena");
        }

        [TestMethod]
        public async Task SayingYesWithoutTheFeeIsRefusedAndKeepsTheCharacterInTown()
        {
            await using var carol = await ByTheArenaMasterAsync("Carol", Fee - 1);
            var question = await AskToGoAsync(carol);
            var answered = carol.Mark();

            await carol.SendAsync(question.YesPacket ?? throw new AssertFailedException("the question carries no answer"));

            await carol.ExpectSinceAsync<SayiPacket>(answered, p => p.VisualId == carol.CharacterId
                && p.Message == Game18NConstString.NotEnoughGoldForReward, "the refusal");
            Assert.IsTrue(await carol.NoneSinceAsync<CMapPacket>(answered, null, TimeSpan.FromSeconds(1)), "the character left town");
            Assert.IsTrue(await carol.NoneSinceAsync<GoldPacket>(answered, null, TimeSpan.Zero), "gold was taken");
        }
    }
}
