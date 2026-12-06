//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.MateService
{
    public interface IMateTrainingService
    {
        // False when the owner is anywhere but their own Miniland, the only place a trainer can stand.
        Task<bool> SummonTrainerAsync(PlayerComponentBundle owner, NpcMonsterDto trainer);

        // A pet's attack level may rise when it hits a trainer, its defence level when a trainer hits it.
        Task TrainAsync(IAliveEntity attacker, IAliveEntity target);
    }
}
