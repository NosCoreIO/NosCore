//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.QuestService
{
    public interface IScriptRunRewardService
    {
        bool HasUnpaidRewards(PlayerComponentBundle character, ScriptDto runStep);

        // Hands over what a tutorial run step gives, once, when the client reports playing it.
        Task GiveAsync(PlayerComponentBundle character, ScriptDto runStep);
    }
}
