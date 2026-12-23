//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    // The Sun Wolf turns on whatever its owner strikes, and on whatever strikes its owner when it has no fight of its own.
    [UsedImplicitly]
    public sealed class SunWolfAggroHandler(IAggroService aggroService)
    {
        [UsedImplicitly]
        public Task Handle(EntityDamagedEvent evt)
        {
            if (!evt.Killed && evt.Attacker is PlayerComponentBundle attacker && attacker.LivingSunWolf() is { } wolf)
            {
                aggroService.Taunt(wolf, evt.Target);
            }
            else if (evt.Target is PlayerComponentBundle target && evt.Attacker.IsAlive
                && target.LivingSunWolf() is { } guard && !aggroService.Current(guard).HasTarget)
            {
                aggroService.AddThreat(guard, evt.Attacker, 1);
            }

            return Task.CompletedTask;
        }
    }
}
