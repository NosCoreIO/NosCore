//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.QuestService.Handlers;
using NosCore.Packets;
using NosCore.Packets.ClientPackets.Quest;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Quest;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.QuestService
{
    // Main story chapters 18-21 (quests 3253-3331). Each test replays one quest's step and checks what NosCore sends,
    // in order.
    [TestClass]
    public class StoryChapters18To21Tests
    {
        private TestWorld World;
        private ClientSession Session;
        private GameObject.Services.QuestService.QuestService Service;
        private IQuestTypeHandler[] Handlers;
        private readonly List<ScriptDto> Scripts = [];
        private readonly List<QuestDto> Quests = [];
        private readonly List<QuestObjectiveDto> Objectives = [];
        private CharacterQuest TrackedQuest;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Session.Character.MapInstance = World.GetBaseMap(0);
            Session.Character.Quests = new ConcurrentDictionary<Guid, CharacterQuest>();
            Session.Character.Level = 90;

            // quest.dat rows of the current client.
            AddQuest(3257, QuestType.Hunt, (470, 5, 5, null));
            AddQuest(3252, QuestType.TimesSpace, (69, 1, 1, null));
            AddQuest(3260, QuestType.TimesSpace, (70, 1, 1, 72));
            AddQuest(3271, QuestType.Collect, (177, 1258, 5, 600));
            AddQuest(1523, QuestType.Collect, (36, 2006, 2, 1000));
            Objectives.Add(new QuestObjectiveDto { QuestObjectiveId = Guid.NewGuid(), QuestId = 1523, FirstData = 37, SecondData = 2006, ThirdData = 2, FourthData = 1000 });
            AddQuest(3280, QuestType.TransmitGold, (328, 10, null, null));
            AddQuest(3281, QuestType.CollectInTs, (71, 1295, 1, 100), target: (162, 13, 46));
            AddQuest(3315, QuestType.CollectMapEntity, (941, 1265, 7, null), target: (168, 146, 122));
            AddQuest(3317, QuestType.Product, (1244, 1, 1, null));
            AddQuest(6060, QuestType.Hunt, (2500, 5, 5, null), secondary: true);
            foreach (var (step, quest) in new[] { (240, 3252), (410, 3257), (490, 3260), (370, 3271), (680, 3280), (710, 3281), (680, 3315), (740, 3317) })
            {
                Scripts.Add(new ScriptDto { ScriptId = 19, ScriptStepId = (short)step, StepType = "quest", Argument1 = (short)quest });
            }

            Handlers =
            [
                World.Create<HuntQuestHandler>(),
                World.Create<TimeSpaceQuestHandler>(),
                World.Create<CollectQuestHandler>(),
                World.Create<CollectInTsQuestHandler>(),
                World.Create<CollectMapEntityQuestHandler>(),
                World.Create<ProductQuestHandler>(),
                World.Create<TransmitGoldQuestHandler>(),
            ];
            Service = new GameObject.Services.QuestService.QuestService(Scripts,
                new GameObject.Services.QuestService.QuestCatalog(Quests, Objectives),
                NullLogger<GameObject.Services.QuestService.QuestService>.Instance, World.Clock, World.LogLanguageLocalizer,
                Handlers, new Mock<IGameEventDispatcher>().Object, new Mock<IQuestRewardService>().Object,
                new Mock<NosCore.GameObject.Services.BattleService.IRandomProvider>().Object);
        }

        [TestMethod]
        public async Task AStoryQuestSitsInTheStorySlot()
        {
            await new Spec("A quest a script step hands out (3253) sits in slot 5 of the quest window, a secondary one (6060) in slot 6")
                .GivenAsync(TakingQuest_, (short)6060)
                .WhenAsync(TakingQuest_, (short)3257)
                .Then(TheQuestWindowShouldHave_, new[] { ((short)3257, (byte)5), ((short)6060, (byte)6) })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastKillGoesStraightToQuestComplete()
        {
            await new Spec("The fifth kill of quest 3257 prints its Hunting line, then quest complete, with no progress window first")
                .GivenAsync(TakingQuest_, (short)3257)
                .AndAsync(Killing_Times, 4)
                .WhenAsync(Killing_Times, 1)
                .Then(TheLinesShouldBe_, new IPacket[]
                {
                    Sayi2(Game18NConstString.Hunting, 6, 470, "5/5"),
                    QuestComplete(),
                    Qsti(3257, QuestType.Hunt, 5, 5, true),
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATimeSpaceQuestCountsItsWinAndNamesTheStone()
        {
            await new Spec("For quest 3260 the window shows 0/1, the win prints the stone's number, then 1/1")
                .GivenAsync(TakingQuest_, (short)3260)
                .And(TheWindowShouldCount_Of_, (short)0, (short)1)
                .WhenAsync(Winning_, (short)70)
                .Then(TheLinesShouldBe_, new IPacket[]
                {
                    Sayi2(Game18NConstString.TimeSpaceCompleted, 8, 72, "1/1"),
                    QuestComplete(),
                    Qsti(3260, QuestType.TimesSpace, 1, 1, true),
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATimeSpaceRowWithoutTheStoneNumberSaysTheStoneIsDone()
        {
            await new Spec("A time-space win for quest 3252, whose fourth column is -1, prints 'Time-Space Stone completed' with the count only")
                .GivenAsync(TakingQuest_, (short)3252)
                .WhenAsync(Winning_, (short)69)
                .Then(TheFirstPacketShouldBe_, Sayi2(Game18NConstString.TimeSpaceStoneCompleted, 9, "1/1"))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGoldHandInSaysWhoWasPaid()
        {
            await new Spec("Handing in quest 3280 takes 100 000 gold, prints 'Talked to' the NPC and quest complete, and the window shows 0/0")
                .GivenAsync(TakingQuest_, (short)3280)
                .And(TheWindowShouldCount_Of_, (short)0, (short)0)
                .And(TheCharacterHas_Gold, 6396152L)
                .WhenAsync(TalkingToNpc_, (short)328)
                .Then(TheLinesShouldBe_, new IPacket[]
                {
                    new GoldPacket { Gold = 6296152 },
                    Sayi2(Game18NConstString.TalkedTo, 6, 328),
                    QuestComplete(),
                    Qsti(3280, QuestType.TransmitGold, 0, 0, true),
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHarvestCountsForItsQuest()
        {
            await new Spec("For quest 3315 the first harvest of object 941 prints 'Collected 1265 1/7' and the window 1/7")
                .GivenAsync(TakingQuest_, (short)3315)
                .WhenAsync(Harvesting_, (short)941)
                .Then(TheLinesShouldBe_, new IPacket[]
                {
                    Sayi2(Game18NConstString.Collected, 7, 1265, "1/7"),
                    Qsti(3315, QuestType.CollectMapEntity, 1, 7, false),
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastHarvestCompletesTheQuest()
        {
            await new Spec("For quest 3315 the seventh harvest clears the target and completes the quest")
                .GivenAsync(TakingQuest_, (short)3315)
                .AndAsync(Harvesting_Times, (short)941, 6)
                .WhenAsync(Harvesting_, (short)941)
                .Then(TheLinesShouldBe_, new IPacket[]
                {
                    Sayi2(Game18NConstString.Collected, 7, 1265, "7/7"),
                    QuestComplete(),
                    TargetOff(168, 146, 122, 3315),
                    Qsti(3315, QuestType.CollectMapEntity, 7, 7, true),
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APickedUpCollectDropCountsForTheQuest()
        {
            await new Spec("For quest 3271 a picked-up 1258 prints 'Collected 1258 1/5' and the window 1/5")
                .GivenAsync(TakingQuest_, (short)3271)
                .WhenAsync(Counting_From_, (short)1258, QuestItemSource.Pickup)
                .Then(TheLinesShouldBe_, new IPacket[]
                {
                    Sayi2(Game18NConstString.Collected, 7, 1258, "1/5"),
                    Qsti(3271, QuestType.Collect, 1, 5, false),
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastCollectDropCompletesTheQuest()
        {
            await new Spec("For quest 3271 the fifth 1258 completes the quest")
                .GivenAsync(TakingQuest_, (short)3271)
                .AndAsync(Counting__Times, (short)1258, 4)
                .WhenAsync(Counting_From_, (short)1258, QuestItemSource.Pickup)
                .Then(TheLinesShouldBe_, new IPacket[]
                {
                    Sayi2(Game18NConstString.Collected, 7, 1258, "5/5"),
                    QuestComplete(),
                    Qsti(3271, QuestType.Collect, 5, 5, true),
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemTwoMonstersGiveCountsForBothObjectives()
        {
            await new Spec("Quest 1523 asks for two of 2006 from monster 36 and two from 37: two pickups complete it")
                .GivenAsync(TakingQuest_, (short)1523)
                .WhenAsync(Counting__Times, (short)2006, 2)
                .Then(TheQuestShouldBeDone)
                .ExecuteAsync();
        }

        private void TheQuestShouldBeDone() => Assert.IsNotNull(TrackedQuest.ObjectivesCompletedOn);

        [TestMethod]
        public async Task ATimeSpaceCollectSaysWhereItCameFrom()
        {
            await new Spec("For quest 3281 a 1295 picked up in time-space 71 prints 'collected from the time-space'")
                .GivenAsync(TakingQuest_, (short)3281)
                .WhenAsync(Counting_From_, (short)1295, QuestItemSource.Pickup)
                .Then(TheLinesShouldBe_, new IPacket[]
                {
                    Sayi2(Game18NConstString.CollectedFromTimeSpace, 7, 1295, "1/1"),
                    QuestComplete(),
                    TargetOff(162, 13, 46, 3281),
                    Qsti(3281, QuestType.CollectInTs, 1, 1, true),
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AProducedQuestItemSaysItWasProduced()
        {
            await new Spec("For quest 3317 producing 1244 prints 'Produced 1244 1/1' and completes the quest")
                .GivenAsync(TakingQuest_, (short)3317)
                .WhenAsync(Counting_From_, (short)1244, QuestItemSource.Production)
                .Then(TheLinesShouldBe_, new IPacket[]
                {
                    Sayi2(Game18NConstString.Produced, 7, 1244, "1/1"),
                    QuestComplete(),
                    Qsti(3317, QuestType.Product, 1, 1, true),
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemNoQuestWantsIsLeftForTheBag()
        {
            await new Spec("An item no open quest counts is not taken")
                .GivenAsync(TakingQuest_, (short)3271)
                .WhenAsync(Counting_From_, (short)1259, QuestItemSource.Pickup)
                .Then(NothingShouldBeSent)
                .And(TheItemShouldNotBeTaken)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHarvestDoesNotFeedACollectQuest()
        {
            await new Spec("An item harvested from a map object does not count for a quest collecting it from drops")
                .GivenAsync(TakingQuest_, (short)3271)
                .WhenAsync(Counting_From_, (short)1258, QuestItemSource.Harvest)
                .Then(TheItemShouldNotBeTaken)
                .ExecuteAsync();
        }

        private bool _taken = true;

        private void AddQuest(short id, QuestType type, (int First, int? Second, int? Third, int? Fourth) data,
            (short X, short Y, short Map)? target = null, bool secondary = false)
        {
            Quests.Add(new QuestDto
            {
                QuestId = id,
                QuestType = type,
                LevelMin = 1,
                LevelMax = 99,
                IsSecondary = secondary,
                QuestLineId = id,
                TargetX = target?.X,
                TargetY = target?.Y,
                TargetMap = target?.Map,
            });
            Objectives.Add(new QuestObjectiveDto
            {
                QuestObjectiveId = Guid.NewGuid(),
                QuestId = id,
                FirstData = data.First,
                SecondData = data.Second,
                ThirdData = data.Third,
                FourthData = data.Fourth,
            });
        }

        private async Task TakingQuest_(short questId)
        {
            await Service.AddQuestAsync(Session.Character, QuestActionType.Achieve, questId);
            TrackedQuest = Session.Character.Quests.Values.Single(q => q.QuestId == questId);
        }

        private async Task Killing_Times(int kills)
        {
            for (var i = 0; i < kills; i++)
            {
                Session.LastPackets.Clear();
                await Service.OnMonsterKilledAsync(Session.Character, new NpcMonsterDto { NpcMonsterVNum = 470 });
            }
        }

        private async Task Winning_(short timeSpaceId)
        {
            Session.LastPackets.Clear();
            if (await Handler(QuestType.TimesSpace).OnScriptedInstanceSucceededAsync(Session.Character, ScriptedInstanceType.TimeSpace,
                    timeSpaceId, 0, TrackedQuest))
            {
                await Service.CompleteQuestAsync(Session.Character, TrackedQuest);
            }
        }

        private void TheCharacterHas_Gold(long gold) => Session.Character.Gold = gold;

        private async Task TalkingToNpc_(short npcVNum)
        {
            Session.LastPackets.Clear();
            if (await Handler(QuestType.TransmitGold).OnNpcTalkedAsync(Session.Character, new NpcMonsterDto { NpcMonsterVNum = npcVNum },
                    TrackedQuest))
            {
                await Service.CompleteQuestAsync(Session.Character, TrackedQuest);
            }
        }

        private async Task Harvesting_(short objectVNum)
        {
            Session.LastPackets.Clear();
            if (await Handler(QuestType.CollectMapEntity).OnMapEntityCollectedAsync(Session.Character,
                    new NpcMonsterDto { NpcMonsterVNum = objectVNum }, TrackedQuest))
            {
                await Service.CompleteQuestAsync(Session.Character, TrackedQuest);
            }
        }

        private async Task Harvesting_Times(short objectVNum, int times)
        {
            for (var i = 0; i < times; i++)
            {
                await Harvesting_(objectVNum);
            }
        }

        private async Task Counting_From_(short vNum, QuestItemSource source)
        {
            Session.LastPackets.Clear();
            _taken = await Service.CountQuestItemAsync(Session.Character, vNum, 1, source);
        }

        private async Task Counting__Times(short vNum, int times)
        {
            for (var i = 0; i < times; i++)
            {
                await Counting_From_(vNum, QuestItemSource.Pickup);
            }
        }

        private IQuestTypeHandler Handler(QuestType type) => Handlers.Single(h => h.QuestType == type);

        private Sayi2Packet Sayi2(Game18NConstString message, byte argumentType, params object[] arguments)
        {
            var packet = new Sayi2Packet
            {
                VisualType = VisualType.Player,
                VisualId = Session.Character.VisualId,
                Type = SayColorType.Red,
                Message = message,
                ArgumentType = argumentType,
                Game18NArguments = new Game18NArguments(Math.Max(1, arguments.Length)),
            };
            foreach (var argument in arguments)
            {
                packet.Game18NArguments.Add(argument);
            }

            return packet;
        }

        private static MsgiPacket QuestComplete() => new() { Type = MessageType.Default, Message = Game18NConstString.QuestComplete };

        private static TargetOffPacket TargetOff(short x, short y, short map, short questId) =>
            new() { TargetX = x, TargetY = y, TargetMap = map, QuestId = questId };

        private QstiPacket Qsti(short questId, QuestType type, short current, short required, bool completed) =>
            new(new QuestSubPacket
            {
                QuestSlot = CharacterQuest.StorySlot,
                QuestId = questId,
                QuestLineId = questId,
                QuestType = type,
                ObjectivesCompleted = completed,
                Objective1Current = current,
                Objective1Required = required,
                QuestToShowInfo = false,
            });

        private void TheLinesShouldBe_(IPacket[] expected)
        {
            var sent = Session.LastPackets.ToList();
            Assert.AreEqual(expected.Length, sent.Count, string.Join(", ", sent.Select(p => p?.GetType().Name)));
            for (var i = 0; i < expected.Length; i++)
            {
                PacketAssert.AreEqual<object>(expected[i], sent[i]);
            }
        }

        private void TheFirstPacketShouldBe_(Sayi2Packet expected) =>
            PacketAssert.AreEqual(expected, Session.LastPackets.First() as Sayi2Packet);

        private void TheQuestWindowShouldHave_((short Quest, byte Slot)[] expected) =>
            CollectionAssert.AreEquivalent(expected, Session.Character.GenerateQuestPacket().QuestSubPackets
                .Select(q => (q.QuestId, q.QuestSlot)).ToArray());

        private void TheWindowShouldCount_Of_(short current, short required)
        {
            var quest = Session.Character.GenerateQuestPacket().QuestSubPackets.Single();
            Assert.AreEqual((current, required), (quest.Objective1Current, quest.Objective1Required));
        }

        private void NothingShouldBeSent() => Assert.AreEqual(0, Session.LastPackets.Count);

        private void TheItemShouldNotBeTaken() => Assert.IsFalse(_taken);
    }
}
