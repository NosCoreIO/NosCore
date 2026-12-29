//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.QuestService;

public interface IQuestRewardService
{
    bool HasRewards(short questId);

    // Mark the quest complete when delivery starts. A failed room check or a player who left before
    // delivery keeps the quest unpaid and returns false.
    Task<bool> GiveAsync(PlayerComponentBundle character, CharacterQuest quest);
}
