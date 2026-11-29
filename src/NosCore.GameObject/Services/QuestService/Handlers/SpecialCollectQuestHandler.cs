//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.QuestService.Handlers;

// The item falls from the monsters whose drop list holds it, and stays with the character.
[UsedImplicitly]
public sealed class SpecialCollectQuestHandler : ItemQuestHandlerBase
{
    public override QuestType QuestType => QuestType.SpecialCollect;

    public override Task<ItemQuestProgress> OnItemsReceivedAsync(PlayerComponentBundle character, CharacterQuest quest, short vNum) =>
        CollectToBagCountAsync(character, quest, vNum);
}
