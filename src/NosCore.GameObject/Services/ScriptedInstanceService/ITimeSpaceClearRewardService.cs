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
        // A win pays these as it ends, in this order, before the score and the chest.
        Task PayReputationAsync(PlayerComponentBundle character, ScriptedInstanceDefinition definition, byte levelPenalty);

        Task PayGoldAsync(PlayerComponentBundle character, ScriptedInstanceDefinition definition, int monstersKilled);

        Task PayFamilyExperienceAsync(PlayerComponentBundle character, ScriptedInstanceDefinition definition);
    }
}
