//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService.MonsterBehaviours;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    // A monster that takes damage may turn on the attacker. Players getting
    // hit is ignored here — player UI/combat feedback is handled by the SuPacket
    // broadcast in BattleService.
    [UsedImplicitly]
    public sealed class MonsterAggroHandler(IMonsterTargetResolver targets)
    {
        [UsedImplicitly]
        public Task Handle(EntityDamagedEvent evt)
        {
            if (evt.Target is not INonPlayableEntity struck || evt.Damage <= 0)
            {
                return Task.CompletedTask;
            }

            targets.StruckBy(struck, evt.Attacker);
            return Task.CompletedTask;
        }
    }
}
