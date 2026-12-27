//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Algorithm.DignityService;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    // Runs after the mates' share, as the kill's dignity always came last. A monster kill earns no reputation.
    [UsedImplicitly]
    [GameEventOrder(1)]
    public sealed class KillDignityHandler(IDignityService dignityService)
    {
        // A kill earns half a point of dignity, so every second one moves the bar.
        [UsedImplicitly]
        public async Task Handle(MonsterKillCreditedEvent evt)
        {
            var player = evt.Character;
            if (player.Ladders.MaxDignity is not { } maximum || player.Dignity >= maximum
                || !dignityService.GivesDignity(player.Level, evt.Monster.Level))
            {
                return;
            }

            player.DignityHalfPoint = !player.DignityHalfPoint;
            if (!player.DignityHalfPoint)
            {
                await player.GainDignityAsync(1);
            }
        }
    }
}
