//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using JetBrains.Annotations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.QuestService.Handlers;

// FirstData: the NPC to talk to.
[UsedImplicitly]
public sealed class Dialog1QuestHandler(List<QuestDto> quests, INpcTalkButtonCatalog talkButtons) : IQuestTypeHandler
{
    public QuestType QuestType => QuestType.Dialog1;

    public async Task<bool> OnNpcTalkedAsync(PlayerComponentBundle character, NpcMonsterDto npc, CharacterQuest quest)
    {
        // A quest that ends on a choice in its opening talk leads nowhere without an answer, so its NPC plays that talk again.
        if (quest.Quest.StartDialogId is { } opening && quest.Quest.QuestObjectives.Any(o => o.FirstData == npc.NpcMonsterVNum)
            && quests.Any(q => q.RequiredQuestId == quest.QuestId && q.OfferedBy is { } choice && talkButtons.DialogOffers(opening, choice)))
        {
            await character.SendPacketAsync(character.GenerateQuestPacket(quest));
            return false;
        }

        return NpcObjectiveProgress.Advance(quest, npc.NpcMonsterVNum, _ => 1)
            && NpcObjectiveProgress.AllReached(quest, _ => 1);
    }
}
