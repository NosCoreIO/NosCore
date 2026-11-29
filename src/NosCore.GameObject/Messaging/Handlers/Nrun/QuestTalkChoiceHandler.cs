//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    // A choice in the closing talk of a quest: each button hands out one of the quests that follow it.
    // The client plays that talk itself and sends the button with the player as its target (as
    // `n_run 2001 1 1 {player}` in the traces), so there is no NPC dialog to check. The quest must be
    // done, and the choices exclude each other: a quest that already follows it closes the others.
    public abstract class QuestTalkChoiceHandler(IQuestService questService, List<QuestDto> quests) : INrunEventHandler
    {
        public abstract NrunRunnerType Runner { get; }

        public bool RequiresNpc => false;

        public Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet)
        {
            var character = session.Character;
            if (quests.FirstOrDefault(q => q.OfferedBy == Runner) is not { RequiredQuestId: { } closed } quest
                || !character.HasDoneRequiredQuest(quest)
                || character.Quests.Values.Any(q => q.Quest.RequiredQuestId == closed))
            {
                return Task.CompletedTask;
            }

            return questService.AddQuestAsync(character, QuestActionType.Achieve, quest.QuestId);
        }
    }

    // n_run 303: "Save him!" at the end of The Survivor.
    [UsedImplicitly]
    public sealed class SaveTheWoundedCrusaderHandler(IQuestService questService, List<QuestDto> quests)
        : QuestTalkChoiceHandler(questService, quests)
    {
        public override NrunRunnerType Runner => NrunRunnerType.QuestMissingScoutOption1;
    }

    // n_run 304: "He needs to get back to town as quickly as possible." at the end of The Survivor.
    [UsedImplicitly]
    public sealed class RushTheWoundedCrusaderToTownHandler(IQuestService questService, List<QuestDto> quests)
        : QuestTalkChoiceHandler(questService, quests)
    {
        public override NrunRunnerType Runner => NrunRunnerType.QuestMissingScoutOption2;
    }
}
