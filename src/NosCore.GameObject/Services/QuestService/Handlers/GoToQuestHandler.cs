//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.QuestService.Handlers;

[UsedImplicitly]
public sealed class GoToQuestHandler : IQuestTypeHandler
{
    public QuestType QuestType => QuestType.GoTo;

    public Task<bool> ValidateAsync(PlayerComponentBundle character, CharacterQuest quest)
    {
        if (quest.Quest.HidesItsPlace)
        {
            return Task.FromResult(false);
        }

        var targetX = quest.Quest.TargetX ?? 0;
        var targetY = quest.Quest.TargetY ?? 0;
        var targetMap = quest.Quest.TargetMap ?? 0;

        // Completing the quest clears its target marker.
        return Task.FromResult(character.MapX <= targetX + 5 && character.MapX >= targetX - 5
            && character.MapY <= targetY + 5 && character.MapY >= targetY - 5
            && character.MapId == targetMap);
    }
}
