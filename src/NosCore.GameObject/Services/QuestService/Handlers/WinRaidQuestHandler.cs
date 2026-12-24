//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.QuestService.Handlers;

// FirstData: the client's raid id; SecondData: how many wins are needed; ThirdData: the NPC to tell about them.
[UsedImplicitly]
public sealed class WinRaidQuestHandler : IQuestTypeHandler
{
    public QuestType QuestType => QuestType.WinRaid;

    public async Task<bool> OnScriptedInstanceSucceededAsync(PlayerComponentBundle character, ScriptedInstanceType type, short instanceId,
        int points, CharacterQuest quest)
    {
        if (type != ScriptedInstanceType.Raid || !await NpcObjectiveProgress.RecordAsync(character, quest, instanceId, quest.RequiredAmount))
        {
            return false;
        }

        if (quest.Quest.QuestObjectives.All(o => o.NpcVNum(QuestType) is null))
        {
            return true;
        }

        await character.SendPacketAsync(quest.GenerateQstiPacket(false));
        return false;
    }

    public Task<bool> OnNpcTalkedAsync(PlayerComponentBundle character, NpcMonsterDto npc, CharacterQuest quest) =>
        Task.FromResult(quest.Quest.QuestObjectives.Any(o => o.NpcVNum(QuestType) == npc.NpcMonsterVNum)
            && NpcObjectiveProgress.AllReached(quest, quest.RequiredAmount));
}
