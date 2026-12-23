//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    [UsedImplicitly]
    public sealed class CombatRestHandler(IClock clock)
    {
        [UsedImplicitly]
        public Task Handle(EntityDamagedEvent evt)
        {
            if (evt.Attacker is PlayerComponentBundle attacker)
            {
                attacker.LastAttack = clock.GetCurrentInstant();
            }
            else if (evt.Attacker is MateComponentBundle mate)
            {
                mate.LastAttack = clock.GetCurrentInstant();
            }

            // Closing the shop is what stands its owner up.
            if (evt.Killed || evt.Target is not PlayerComponentBundle target || !target.IsSitting || target.InShop)
            {
                return Task.CompletedTask;
            }

            return target.StandUpAsync();
        }
    }
}
