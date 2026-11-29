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
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.QuestService.Handlers;

// FirstData: the map object to collect, SecondData: the item it yields, ThirdData: how many times.
[UsedImplicitly]
public sealed class CollectMapEntityQuestHandler : IQuestTypeHandler
{
    private const byte ItemArgument = 7;

    public QuestType QuestType => QuestType.CollectMapEntity;

    public async Task<bool> OnMapEntityCollectedAsync(PlayerComponentBundle character, NpcMonsterDto mapObject, CharacterQuest quest)
    {
        if (!NpcObjectiveProgress.Advance(quest, mapObject.NpcMonsterVNum, NpcObjectiveProgress.Times))
        {
            return false;
        }

        foreach (var objective in quest.Quest.QuestObjectives.Where(o => o.FirstData == mapObject.NpcMonsterVNum
                     && o.ItemVNum(QuestType) is > 0))
        {
            await character.SendPacketAsync(character.GenerateSayi2(SayColorType.Red, Game18NConstString.Collected, ItemArgument,
                objective.ItemVNum(QuestType).GetValueOrDefault(),
                $"{quest.ObjectiveProgress.GetValueOrDefault(objective.QuestObjectiveId)}/{NpcObjectiveProgress.Times(objective)}"));
        }

        if (NpcObjectiveProgress.AllReached(quest, NpcObjectiveProgress.Times))
        {
            return true;
        }

        await character.SendPacketAsync(quest.GenerateQstiPacket(false));
        return false;
    }
}
