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
        [UsedImplicitly]
        public async Task Handle(MonsterKillCreditedEvent evt)
        {
            var player = evt.Character;
            var shownBefore = player.ShownIcon;
            await AwardDignityAsync(player, evt.Monster.Level);
            await player.ShowIconChangeAsync(shownBefore);
        }

        // A kill earns half a point of dignity, so every second one moves the bar. Which chat line, if any, tells the
        // player is not known yet (#4979), so none is sent.
        private async Task AwardDignityAsync(PlayerComponentBundle player, byte monsterLevel)
        {
            if (player.Ladders.MaxDignity is not { } maximum || player.Dignity >= maximum
                || !dignityService.GivesDignity(player.Level, monsterLevel))
            {
                return;
            }
            player.DignityHalfPoint = !player.DignityHalfPoint;
            if (player.DignityHalfPoint)
            {
                return;
            }
            player.Dignity = (short)(player.Dignity + 1);
            await player.SendPacketAsync(player.GenerateFd());
        }
    }
}
