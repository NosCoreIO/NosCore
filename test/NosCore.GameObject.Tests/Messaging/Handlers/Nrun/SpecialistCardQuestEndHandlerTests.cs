//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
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
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Nrun
{
    [TestClass]
    public class SpecialistCardQuestEndHandlerTests
    {
        private const short ClosingTalk = 6332;
        private const short CardLine = 2;

        private TestWorld World;
        private ClientSession Session;
        private Mock<IQuestService> QuestService;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            QuestService = World.Freeze<Mock<IQuestService>>();
            World.Inject(new List<NpcTalkButtonDto>
            {
                new() { NpcTalkButtonId = Guid.NewGuid(), DialogId = ClosingTalk, Runner = NrunRunnerType.GetXSPCard, Argument = CardLine },
            });
            World.UseReal<INpcTalkButtonCatalog, NpcTalkButtonCatalog>();
        }

        private void Hold(short questId, int? endDialog, bool objectivesDone, bool claimed = false, byte slot = 3) =>
            Session.Character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
            {
                QuestId = questId,
                Slot = slot,
                ObjectivesCompletedOn = objectivesDone ? Instant.FromUnixTimeSeconds(1) : null,
                CompletedOn = claimed ? Instant.FromUnixTimeSeconds(2) : null,
                Quest = new GameObject.Services.QuestService.Quest { QuestId = questId, EndDialogId = endDialog, QuestObjectives = [] },
            });

        private Task CloseAsync(short line) => World.Create<SpecialistCardQuestEndHandler>()
            .HandleAsync(Session, null, new NrunPacket { Runner = NrunRunnerType.GetXSPCard, Type = line });

        [TestMethod]
        public async Task ClosingTheLinesLastTalkClaimsItsQuest()
        {
            Hold(2013, ClosingTalk, objectivesDone: true, slot: 4);

            await CloseAsync(CardLine);

            QuestService.Verify(q => q.ClaimQuestAsync(It.IsAny<PlayerComponentBundle>(), 4), Times.Once);
        }

        [TestMethod]
        public async Task AnotherLinesButtonClaimsNothing()
        {
            Hold(2013, ClosingTalk, objectivesDone: true);

            await CloseAsync(3);

            QuestService.Verify(q => q.ClaimQuestAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<int>()), Times.Never);
        }

        [TestMethod]
        public async Task AQuestStillUnderWayClaimsNothing()
        {
            Hold(2013, ClosingTalk, objectivesDone: false);

            await CloseAsync(CardLine);

            QuestService.Verify(q => q.ClaimQuestAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<int>()), Times.Never);
        }

        [TestMethod]
        public async Task AnAlreadyClaimedQuestPaysNoSecondCard()
        {
            Hold(2013, ClosingTalk, objectivesDone: true, claimed: true);

            await CloseAsync(CardLine);

            QuestService.Verify(q => q.ClaimQuestAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<int>()), Times.Never);
        }

        [TestMethod]
        public async Task ADoneQuestWithAnotherClosingTalkClaimsNothing()
        {
            Hold(2025, 6400, objectivesDone: true);

            await CloseAsync(CardLine);

            QuestService.Verify(q => q.ClaimQuestAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<int>()), Times.Never);
        }
    }
}
