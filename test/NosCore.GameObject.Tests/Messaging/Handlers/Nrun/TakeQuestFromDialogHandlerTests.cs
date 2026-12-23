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
using Moq;
using NodaTime;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Nrun
{
    [TestClass]
    public class TakeQuestFromDialogHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IQuestService> QuestService;
        private readonly List<QuestDto> Quests =
        [
            new() { QuestId = 6864, QuestType = QuestType.WinRaid, LevelMin = 20, LevelMax = 99, QuestLineId = 6864 },
            new() { QuestId = 5007, QuestType = QuestType.Hunt, LevelMin = 80, LevelMax = 99, RequiredQuestId = 5006 },
            new() { QuestId = 6807, QuestType = QuestType.Dialog1, LevelMin = 80, LevelMax = 99 },
            new() { QuestId = 6332, QuestType = QuestType.Dialog1, LevelMin = 80, LevelMax = 99 },
            new() { QuestId = 6839, QuestType = QuestType.Dialog1, LevelMin = 80, LevelMax = 99 },
            new() { QuestId = 7090, QuestType = QuestType.Dialog1, LevelMin = 80, LevelMax = 99 },
            new() { QuestId = 2000, QuestType = QuestType.Dialog1, LevelMin = 1, LevelMax = 99, QuestLineId = 2000, NextQuestId = 2001 },
            new() { QuestId = 2001, QuestType = QuestType.Hunt, LevelMin = 1, LevelMax = 99, QuestLineId = 2000, NextQuestId = 2002 },
            new() { QuestId = 2002, QuestType = QuestType.Hunt, LevelMin = 1, LevelMax = 99, QuestLineId = 2000 },
        ];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            QuestService = World.Freeze<Mock<IQuestService>>();
            World.Inject(Quests);
            World.Inject(new List<NpcTalkButtonDto>
            {
                new() { NpcTalkButtonId = Guid.NewGuid(), DialogId = QuestGiverDialog, Runner = NrunRunnerType.GetXQuest, Argument = 6864 },
                new() { NpcTalkButtonId = Guid.NewGuid(), DialogId = QuestGiverDialog, Runner = NrunRunnerType.GetXQuest, Argument = 5007 },
                new() { NpcTalkButtonId = Guid.NewGuid(), DialogId = QuestGiverDialog, Runner = NrunRunnerType.GetXQuest, Argument = 1 },
                new() { NpcTalkButtonId = Guid.NewGuid(), DialogId = QuestGiverDialog, Runner = NrunRunnerType.GetXSPQuest, Argument = 6864 },
                new() { NpcTalkButtonId = Guid.NewGuid(), DialogId = QuestGiverDialog, Runner = NrunRunnerType.GetXSPQuest, Argument = 5007 },
                new() { NpcTalkButtonId = Guid.NewGuid(), DialogId = QuestGiverDialog, Runner = NrunRunnerType.GetQuestTheMerlingsCurse, Argument = 6807 },
                new() { NpcTalkButtonId = Guid.NewGuid(), DialogId = QuestGiverDialog, Runner = NrunRunnerType.GetQuestASpecialEnergy, Argument = 6332 },
                new() { NpcTalkButtonId = Guid.NewGuid(), DialogId = QuestGiverDialog, Runner = NrunRunnerType.GetQuestTheTalkingMouse, Argument = 6839 },
                new() { NpcTalkButtonId = Guid.NewGuid(), DialogId = QuestGiverDialog, Runner = NrunRunnerType.GetQuestACuriousRabbit, Argument = 7090 },
                new() { NpcTalkButtonId = Guid.NewGuid(), DialogId = QuestGiverDialog, Runner = NrunRunnerType.GetXSPQuest, Argument = 2000 },
            });
            World.UseReal<INpcTalkButtonCatalog, NpcTalkButtonCatalog>();
            QuestGiver = NpcWithDialog(1, QuestGiverDialog);
        }

        private const short QuestGiverDialog = 11;

        private NpcComponentBundle QuestGiver;

        private NpcComponentBundle NpcWithDialog(int npcId, short dialog)
        {
            var map = World.GetBaseMap(TestWorld.TestMapId);
            return new NpcComponentBundle(map.EcsWorld.CreateNpc(npcId, new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 10 }, map,
                1, 1, 0, 1, 1, false, false, dialog, 0, 0, null), map.EcsWorld);
        }

        private Task TakeAsync(short questId) => TakeFromAsync(QuestGiver, questId);

        private Task TakeFromAsync(NpcComponentBundle npc, short questId) => World.Create<TakeQuestFromDialogHandler>()
            .HandleAsync(Session, npc, new NrunPacket { Runner = NrunRunnerType.GetXQuest, Type = questId });

        [TestMethod]
        public void EveryQuestButtonRunnerIsAnswered()
        {
            var handler = World.Create<TakeQuestFromDialogHandler>();

            Assert.IsTrue(new[]
            {
                NrunRunnerType.GetXQuest, NrunRunnerType.GetXSPQuest, NrunRunnerType.GetQuestTheMerlingsCurse,
                NrunRunnerType.GetQuestASpecialEnergy, NrunRunnerType.GetQuestTheTalkingMouse, NrunRunnerType.GetQuestACuriousRabbit,
            }.All(handler.Handles));
            Assert.IsFalse(handler.Handles(NrunRunnerType.Teleport));
        }

        [TestMethod]
        public async Task AQuestOfferedUnderAnotherButtonIsRefused()
        {
            await World.Create<TakeQuestFromDialogHandler>()
                .HandleAsync(Session, QuestGiver, new NrunPacket { Runner = NrunRunnerType.GetQuestTheMerlingsCurse, Type = 6864 });

            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<QuestActionType>(), It.IsAny<short>()), Times.Never);
        }

        [TestMethod]
        public async Task TheDialogButtonHandsOutItsQuest()
        {
            await TakeAsync(6864);

            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), QuestActionType.Achieve, 6864), Times.Once);
        }

        [TestMethod]
        public async Task TheSpecialistQuestButtonHandsOutItsQuest()
        {
            await World.Create<TakeQuestFromDialogHandler>()
                .HandleAsync(Session, QuestGiver, new NrunPacket { Runner = NrunRunnerType.GetXSPQuest, Type = 6864 });

            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), QuestActionType.Achieve, 6864), Times.Once);
        }

        [TestMethod]
        public async Task TheSpecialistQuestButtonWaitsForTheQuestBeforeIt()
        {
            await World.Create<TakeQuestFromDialogHandler>()
                .HandleAsync(Session, QuestGiver, new NrunPacket { Runner = NrunRunnerType.GetXSPQuest, Type = 5007 });

            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<QuestActionType>(), It.IsAny<short>()), Times.Never);
        }

        [TestMethod]
        public async Task AnNpcWhoseDialogDoesNotOfferTheQuestHandsOutNothing()
        {
            await TakeFromAsync(NpcWithDialog(2, 12), 6864);

            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<QuestActionType>(), It.IsAny<short>()), Times.Never);
        }

        [TestMethod]
        public async Task TheSpecialistQuestButtonOfAnotherNpcHandsOutNothing()
        {
            await World.Create<TakeQuestFromDialogHandler>()
                .HandleAsync(Session, NpcWithDialog(2, 12), new NrunPacket { Runner = NrunRunnerType.GetXSPQuest, Type = 6864 });

            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<QuestActionType>(), It.IsAny<short>()), Times.Never);
        }

        [TestMethod]
        public async Task TheMerlingsCurseButtonHandsOutTheQuestItNames()
        {
            await World.Create<TakeQuestFromDialogHandler>()
                .HandleAsync(Session, QuestGiver, new NrunPacket { Runner = NrunRunnerType.GetQuestTheMerlingsCurse, Type = 6807 });

            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), QuestActionType.Achieve, 6807), Times.Once);
        }

        [TestMethod]
        public async Task TheMerlingsCurseButtonRefusesAnotherQuestsId()
        {
            await World.Create<TakeQuestFromDialogHandler>()
                .HandleAsync(Session, QuestGiver, new NrunPacket { Runner = NrunRunnerType.GetQuestTheMerlingsCurse, Type = 6839 });

            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<QuestActionType>(), It.IsAny<short>()), Times.Never);
        }

        [TestMethod]
        public async Task TheSpecialistStoryButtonsHandOutTheQuestTheyName()
        {
            await World.Create<TakeQuestFromDialogHandler>()
                .HandleAsync(Session, QuestGiver, new NrunPacket { Runner = NrunRunnerType.GetQuestASpecialEnergy, Type = 6332 });
            await World.Create<TakeQuestFromDialogHandler>()
                .HandleAsync(Session, QuestGiver, new NrunPacket { Runner = NrunRunnerType.GetQuestTheTalkingMouse, Type = 6839 });
            await World.Create<TakeQuestFromDialogHandler>()
                .HandleAsync(Session, QuestGiver, new NrunPacket { Runner = NrunRunnerType.GetQuestACuriousRabbit, Type = 7090 });

            foreach (short questId in new short[] { 6332, 6839, 7090 })
            {
                QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), QuestActionType.Achieve, questId), Times.Once);
            }
        }

        [TestMethod]
        public async Task AQuestWhoseLineIsStillHeldIsRefused()
        {
            Session.Character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
            {
                QuestId = 6865,
                Quest = new GameObject.Services.QuestService.Quest { QuestId = 6865, QuestLineId = 6864, QuestObjectives = [] },
            });

            await World.Create<TakeQuestFromDialogHandler>()
                .HandleAsync(Session, QuestGiver, new NrunPacket { Runner = NrunRunnerType.GetXSPQuest, Type = 6864 });

            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<QuestActionType>(), It.IsAny<short>()), Times.Never);
            Assert.AreEqual(Game18NConstString.AlreadyCompletingSameQuestType, Session.LastPackets.OfType<SayiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task AskingForADoneQuestHandsOutTheFirstOneAfterItStillToDo()
        {
            GivenDoneQuests(2000, 2001);

            await TakeChainAsync();

            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), QuestActionType.Achieve, 2002), Times.Once);
            QuestService.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task AChainDoneToItsEndHandsOutNothing()
        {
            GivenDoneQuests(2000, 2001, 2002);

            await TakeChainAsync();

            QuestService.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task ADoneRingOfQuestsHandsOutNothing()
        {
            Quests.Single(q => q.QuestId == 2002).NextQuestId = 2000;
            GivenDoneQuests(2000, 2001, 2002);

            await TakeChainAsync();

            QuestService.VerifyNoOtherCalls();
        }

        private Task TakeChainAsync() => World.Create<TakeQuestFromDialogHandler>()
            .HandleAsync(Session, QuestGiver, new NrunPacket { Runner = NrunRunnerType.GetXSPQuest, Type = 2000 });

        private void GivenDoneQuests(params short[] questIds)
        {
            foreach (var questId in questIds)
            {
                Session.Character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
                {
                    QuestId = questId,
                    CompletedOn = Instant.FromUtc(2026, 1, 1, 0, 0),
                    Quest = new GameObject.Services.QuestService.Quest { QuestId = questId, QuestLineId = 2000, QuestObjectives = [] },
                });
            }
        }

        [TestMethod]
        public async Task AnUnknownQuestIsIgnored()
        {
            await TakeAsync(1);

            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<QuestActionType>(), It.IsAny<short>()), Times.Never);
        }

        [TestMethod]
        public async Task AQuestWaitsForTheOneBeforeIt()
        {
            await TakeAsync(5007);

            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<QuestActionType>(), It.IsAny<short>()), Times.Never);
        }

        [TestMethod]
        public async Task AQuestIsHandedOutOnceTheOneBeforeItIsDone()
        {
            Session.Character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
            {
                QuestId = 5006,
                CompletedOn = Instant.FromUnixTimeSeconds(1),
                Quest = new GameObject.Services.QuestService.Quest { QuestId = 5006, QuestObjectives = [] },
            });

            await TakeAsync(5007);

            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), QuestActionType.Achieve, 5007), Times.Once);
        }
    }
}
