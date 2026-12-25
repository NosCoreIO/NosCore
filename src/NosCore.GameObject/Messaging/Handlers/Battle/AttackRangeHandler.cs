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
    [UsedImplicitly]
    public sealed class AttackRangeHandler(IBuffService buffs)
    {
        [UsedImplicitly]
        public Task Handle(AttackRangeChangedEvent evt) =>
            evt.Target is PlayerComponentBundle player
                ? player.SendPacketAsync(AliveEntityExtension.GenerateBfd(SkillReach.RangeBonus(buffs, player)))
                : Task.CompletedTask;
    }
}
