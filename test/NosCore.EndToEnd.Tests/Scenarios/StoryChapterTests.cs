//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.ClientPackets.Quest;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.Quest;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    // A story chapter an NPC hands out does not follow on by itself: playing the chapter before it to
    // its end names that NPC, and taking the chapter from it clears the name.
    [TestClass]
    public class StoryChapterTests
    {
        private static readonly ScriptClientPacket AcknowledgeTheLastStep = new()
        {
            Type = QuestActionType.Dialog, FirstArgument = WorldData.FirstChapter, SecondArgument = WorldData.ChapterStep
        };

        private static readonly RequestNpcPacket TalkToTheStoryteller = new() { Type = VisualType.Npc, TargetId = WorldData.Storyteller };

        private static readonly NrunPacket TakeTheNextChapter = new()
        {
            Runner = NrunRunnerType.GetQuestFromList, Type = WorldData.NextChapter, VisualType = VisualType.Npc,
            VisualId = WorldData.Storyteller
        };

        [TestMethod]
        public async Task FinishingAChapterNamesTheNpcThatHandsOutTheNext()
        {
            await using var client = await OnTheLastStepOfTheFirstChapterAsync("Reader");
            var mark = client.Mark();

            await client.SendAsync(AcknowledgeTheLastStep);

            PacketAssert.AreEqual(QuestNpc(WorldData.StorytellerVNum), await client.ExpectSinceAsync<QnpcPacket>(mark));
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.ClickButtonToSearachNewQuests },
                await client.ExpectSinceAsync<MsgiPacket>(mark));
        }

        [TestMethod]
        public async Task TakingTheChapterFromItsNpcClearsTheName()
        {
            await using var client = await OnTheLastStepOfTheFirstChapterAsync("Listener");
            await client.SendAsync(AcknowledgeTheLastStep);
            await client.ExpectAsync<QnpcPacket>();

            var answered = await AnswerYesAsync(client);

            PacketAssert.AreEqual(new ScriptPacket { ScriptId = WorldData.NextChapter, ScriptStepId = WorldData.ChapterStep },
                await client.ExpectSinceAsync<ScriptPacket>(answered));
            PacketAssert.AreEqual(QuestNpc(null), await client.ExpectSinceAsync<QnpcPacket>(answered));
        }

        [TestMethod]
        public async Task PickingTheChapterAsksBeforeStartingIt()
        {
            await using var client = await OnTheLastStepOfTheFirstChapterAsync("Hesitant");
            await TalkToTheStorytellerAsync(client);
            var mark = client.Mark();

            await client.SendAsync(TakeTheNextChapter);

            PacketAssert.AreEqual(new QnaiPacket { YesPacket = Confirmed(TakeTheNextChapter), Question = Game18NConstString.CannotAbandonMainQuest },
                await client.ExpectSinceAsync<QnaiPacket>(mark));
            Assert.IsTrue(await client.NoneSinceAsync<ScriptPacket>(mark, null, TimeSpan.FromSeconds(1)), "nothing starts before the answer");
        }

        [TestMethod]
        public async Task TakingTheChapterMidwayThroughThePreviousOneSaysAMainQuestIsUnderway()
        {
            await using var client = await OnStepOfTheFirstChapterAsync("Midway", WorldData.FirstChapterOpening);

            var answered = await AnswerYesAsync(client);

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.AlreadyAMainQuest },
                await client.ExpectSinceAsync<MsgiPacket>(answered));
            Assert.IsTrue(await client.NoneSinceAsync<ScriptPacket>(answered, null, TimeSpan.FromSeconds(1)), "the chapter does not start");
        }

        [TestMethod]
        [SilentRequest("script", "the run was already paid")]
        public async Task ARunIsPaidOnceEvenAfterSigningInAgain()
        {
            var played = new ScriptClientPacket { Type = QuestActionType.Achieve, FirstArgument = WorldData.Run };
            var player = await Harness.AddPlayerAsync("Runner", configure: c => c.CurrentScriptId = WorldData.RunStep);
            await using (var client = await Harness.EnterAsync(player))
            {
                await client.SendAsync(played);
                await client.ExpectSinceAsync<IvnPacket>(0, Seeds, "the run's seeds");
            }

            await using var back = await Harness.ComeBackAsync(player);
            await back.ExpectSinceAsync<ScriptPacket>(0, p => p.ScriptId == WorldData.RunChapter, "the run to play again");
            var again = back.Mark();

            await back.SendAsync(played);

            await back.HandledAsync();
            Assert.IsFalse(back.Since<IvnPacket>(again).Any(Seeds), "the run was paid twice");
        }

        [TestMethod]
        public async Task ClosingARunWithAFullBagLeavesItToBePaidOnReturn()
        {
            var played = new ScriptClientPacket { Type = QuestActionType.Achieve, FirstArgument = WorldData.Run };
            var closed = new ScriptClientPacket { Type = QuestActionType.Dialog, FirstArgument = WorldData.RunChapter, SecondArgument = WorldData.ChapterStep };
            var player = await Harness.AddPlayerAsync("Learner", configure: c => c.CurrentScriptId = WorldData.RunStep);
            for (short slot = 0; slot < WorldData.EtcSlots; slot++)
            {
                await Harness.GiveAsync(player, WorldData.Pebble, 1, slot);
            }

            await using (var client = await Harness.EnterAsync(player))
            {
                await client.ExpectSinceAsync<ScriptPacket>(0, p => p.ScriptId == WorldData.RunChapter);
                var report = client.Mark();
                await client.SendAsync(played);
                await client.SendAsync(closed);
                await client.ExpectSinceAsync<SayiPacket>(report, p => p.Message == Game18NConstString.NotEnoughSpace);
                await client.HandledAsync();
                Assert.IsFalse(client.Since<ScriptPacket>(report).Any(), "the story moved on without paying the run");

                await client.SendAsync(new PutPacket { PocketType = PocketType.Etc, Slot = 0, Amount = 1 });
                await client.HandledAsync();
            }

            await using var back = await Harness.ComeBackAsync(player);
            await back.ExpectSinceAsync<ScriptPacket>(0, p => p.ScriptId == WorldData.RunChapter);
            var again = back.Mark();
            await back.SendAsync(played);
            await back.SendAsync(closed);
            await back.ExpectSinceAsync<IvnPacket>(again, Seeds, "the run's seeds");
            await back.ExpectSinceAsync<ScriptPacket>(again, p => p.ScriptId == WorldData.HuntChapter, "the next chapter");
        }

        [TestMethod]
        public async Task TheStoryMovesOnForAPlayerWhoLeftBeforeReportingTheQuestItWaitsFor()
        {
            var player = await Harness.AddPlayerAsync("Hunter", WorldData.Meadow, 30, 71, c => c.CurrentScriptId = WorldData.HuntStep);
            await Harness.GiveQuestAsync(player, WorldData.PrizeQuest);
            await using (var client = await Harness.EnterAsync(player))
            {
                await Steps.KillAsync(client, WorldData.Prey);
                await client.ExpectAsync<MsgiPacket>(p => p.Message == Game18NConstString.QuestComplete, "the quest done");
            }

            await using var back = await Harness.ComeBackAsync(player);

            PacketAssert.AreEqual(new ScriptPacket { ScriptId = WorldData.HuntChapter, ScriptStepId = WorldData.ChapterStep },
                await back.ExpectSinceAsync<ScriptPacket>(0));
        }

        private static bool Seeds(IvnPacket packet) =>
            packet.Type == PocketType.Etc && packet.IvnSubPackets?.Any(s => s is { VNum: WorldData.Seed }) == true;

        private static async Task TalkToTheStorytellerAsync(TestClient client)
        {
            var mark = client.Mark();
            await client.SendAsync(TalkToTheStoryteller);
            await client.ExpectSinceAsync<NpcReqPacket>(mark, p => p.TargetId == WorldData.Storyteller);
        }

        private static async Task<int> AnswerYesAsync(TestClient client)
        {
            await TalkToTheStorytellerAsync(client);
            var mark = client.Mark();
            await client.SendAsync(TakeTheNextChapter);
            var asked = await client.ExpectSinceAsync<QnaiPacket>(mark);
            var answered = client.Mark();
            await client.SendAsync(asked.YesPacket ?? throw new AssertFailedException("the question carries no answer"));
            return answered;
        }

        private static NrunPacket Confirmed(NrunPacket pick) => new()
        {
            Runner = pick.Runner, Type = pick.Type, VisualType = pick.VisualType, VisualId = pick.VisualId, Unknown4 = 1
        };

        private static Task<TestClient> OnTheLastStepOfTheFirstChapterAsync(string name) =>
            OnStepOfTheFirstChapterAsync(name, WorldData.FirstChapterLastStep);

        private static async Task<TestClient> OnStepOfTheFirstChapterAsync(string name, Guid step)
        {
            var player = await Harness.AddPlayerAsync(name, x: WorldData.StorytellerX - 1, y: WorldData.StorytellerY, configure: c =>
            {
                c.Level = 20;
                c.CurrentScriptId = step;
            });
            var client = Harness.Client(player);
            var arrival = await client.EnterWorldAsync(player.Slot);
            Assert.IsTrue(arrival.OfType<ScriptPacket>().Any(p => p.ScriptId == WorldData.FirstChapter), "the character is on the first chapter");
            return client;
        }

        private static QnpcPacket QuestNpc(short? npcVNum) => new()
        {
            SubPackets =
            [
                new QnpcSubPacket { Unknown0 = npcVNum, Unknown1 = WorldData.Town, Unknown2 = WorldData.NextChapterLevel },
                .. Enumerable.Range(0, 9).Select(_ => new QnpcSubPacket()),
            ],
        };
    }
}
