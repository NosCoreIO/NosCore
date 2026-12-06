//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.QuestService.Handlers;

// A score quest asks for a time-space (first column) cleared with at least the score in the second column.
// The quest window shows the best score so far against the one required.
[UsedImplicitly]
public sealed class TsPointQuestHandler : IQuestTypeHandler
{
    public QuestType QuestType => QuestType.TsPoint;

    public async Task<bool> OnScriptedInstanceSucceededAsync(PlayerComponentBundle character, ScriptedInstanceType type, short instanceId,
        int points, CharacterQuest quest)
    {
        if (type != ScriptedInstanceType.TimeSpace)
        {
            return false;
        }

        var raised = false;
        foreach (var objective in quest.Quest.QuestObjectives.Where(o => o.FirstData == instanceId))
        {
            var best = Math.Min(points, objective.RequiredAmount(QuestType));
            if (best > quest.ObjectiveProgress.GetValueOrDefault(objective.QuestObjectiveId))
            {
                quest.ObjectiveProgress[objective.QuestObjectiveId] = best;
                raised = true;
            }
        }

        if (!raised)
        {
            return false;
        }

        if (NpcObjectiveProgress.AllReached(quest, o => o.RequiredAmount(QuestType)))
        {
            return true;
        }

        await character.SendPacketAsync(quest.GenerateQstiPacket(false));
        return false;
    }
}
