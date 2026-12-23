//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.GameObject.Ecs;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.QuestService.Handlers;

[UsedImplicitly]
public sealed class WearQuestHandler : ItemQuestHandlerBase
{
    public override QuestType QuestType => QuestType.Wear;

    // Putting the item on is not enough: the quest ends when its NPC sees the character wearing it.
    public override async Task<ItemQuestProgress> OnNpcDialogRequestedAsync(PlayerComponentBundle character, CharacterQuest quest, short npcVNum)
    {
        if (!quest.Quest.QuestObjectives.Any(o => o.NpcVNum(QuestType) == npcVNum && IsWearing(character, o.ItemVNum(QuestType))))
        {
            return ItemQuestProgress.None;
        }

        await character.SendPacketAsync(character.TalkedToLine(npcVNum));
        return ItemQuestProgress.Completed;
    }

    private static bool IsWearing(PlayerComponentBundle character, int? vNum) =>
        character.Inventory.Values.Any(i => i.Type == NoscorePocketType.Wear && i.ItemInstance.ItemVNum == vNum);
}
