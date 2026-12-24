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
    public sealed class SummonOnDefenceHandler(ISummonService summonService, IHeldEffectService heldEffects)
    {
        [UsedImplicitly]
        public Task Handle(EntityDamagedEvent evt) =>
            evt.Killed || evt.Target is not (MonsterComponentBundle or PlayerComponentBundle) || evt.Target.MapInstance == null
                ? Task.CompletedTask
                : summonService.SummonOnDefenceAsync(evt.Target, heldEffects.Of(evt.Target));
    }
}
