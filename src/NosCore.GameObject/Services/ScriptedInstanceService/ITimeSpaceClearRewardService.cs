//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.Instances.Abstractions;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    public interface ITimeSpaceClearRewardService
    {
        // The reputation, gold and family experience a win pays as it ends, before the score and the chest.
        Task PayAsync(PlayerComponentBundle character, ScriptedInstanceDefinition definition, int monstersKilled);
    }
}
