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
using NosCore.GameObject.Ecs;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.QuestService.Handlers;

[UsedImplicitly]
public sealed class TamePetsQuestHandler : IQuestTypeHandler
{
    public QuestType QuestType => UnnamedQuestTypes.TamePets;

    public Task<bool> ValidateAsync(PlayerComponentBundle character, CharacterQuest quest) =>
        Task.FromResult(quest.AreObjectivesComplete());

    public async Task<bool> OnMonsterTamedAsync(PlayerComponentBundle character, NpcMonsterDto mob, CharacterQuest quest)
    {
        var open = quest.Quest.QuestObjectives.FirstOrDefault(o => o.FirstData == mob.BaseStarRating
            && quest.ObjectiveProgress.GetValueOrDefault(o.QuestObjectiveId) < quest.RequiredAmount(o));
        if (open == null)
        {
            return false;
        }

        quest.ObjectiveProgress.AddOrUpdate(open.QuestObjectiveId, 1, (_, count) => count + 1);
        if (quest.AreObjectivesComplete())
        {
            return true;
        }

        await character.SendPacketAsync(quest.GenerateQstiPacket(false));
        return false;
    }
}
