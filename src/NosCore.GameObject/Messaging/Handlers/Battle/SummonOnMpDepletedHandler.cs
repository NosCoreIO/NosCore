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
    [UsedImplicitly]
    public sealed class SummonOnMpDepletedHandler(ISummonService summonService)
    {
        [UsedImplicitly]
        public Task Handle(MpDepletedEvent evt) => evt.Target is MonsterComponentBundle { IsAlive: true } monster
            ? summonService.SummonOutOfMpAsync(monster)
            : Task.CompletedTask;
    }
}
