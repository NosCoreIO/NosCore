//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.MateService;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    [UsedImplicitly]
    public sealed class MateTrainingHandler(IMateTrainingService mateTrainingService)
    {
        [UsedImplicitly]
        public Task Handle(EntityDamagedEvent evt) =>
            evt.Damage > 0 ? mateTrainingService.TrainAsync(evt.Attacker, evt.Target) : Task.CompletedTask;
    }
}
