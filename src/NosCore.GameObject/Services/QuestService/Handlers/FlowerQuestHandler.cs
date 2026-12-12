//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.QuestService.Handlers;

// A Sound Flower quest counts every monster the player kills.
[UsedImplicitly]
public sealed class FlowerQuestHandler : KillQuestHandlerBase
{
    public override QuestType QuestType => QuestType.FlowerQuest;

    protected override bool NamesTheMonster => false;

    protected override bool Counts(PlayerComponentBundle character, NpcMonsterDto mob, QuestObjectiveDto objective) => true;
}
