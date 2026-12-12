//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    // Only monsters: on worn armour the summoned monster's side is not known.
    [UsedImplicitly]
    public sealed class SummonOnDefenceHandler(ISummonService summonService)
    {
        [UsedImplicitly]
        public Task Handle(EntityDamagedEvent evt) =>
            evt.Killed || evt.Target is not MonsterComponentBundle { MapInstance: not null } monster
                ? Task.CompletedTask
                : summonService.SummonOnDefenceAsync(monster);
    }
}
