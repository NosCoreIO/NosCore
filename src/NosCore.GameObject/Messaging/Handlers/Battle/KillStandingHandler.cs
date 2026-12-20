//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Algorithm.ReputationService;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.PenaltyService;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    // Runs after the mates' share, as the kill's reputation and dignity always came last.
    [UsedImplicitly]
    [GameEventOrder(1)]
    public sealed class KillStandingHandler(IReputationService reputationService, IPenaltyService penaltyService)
    {
        [UsedImplicitly]
        public async Task Handle(MonsterKillCreditedEvent evt)
        {
            var player = evt.Character;
            var shownBefore = player.ShownIcon;
            await AwardReputationAsync(evt);
            await AwardDignityAsync(player, evt.Monster.Level);
            await player.ShowIconChangeAsync(shownBefore);
        }

        private async Task AwardReputationAsync(MonsterKillCreditedEvent evt)
        {
            var player = evt.Character;
            var reputation = reputationService.GetMonsterKillReputation(evt.Monster.Level);
            if (player.MapInstance.MapInstanceType != MapInstanceType.BaseMapInstance || reputation == 0
                || !await player.MayGainReputationAsync(penaltyService))
            {
                return;
            }
            player.Reputation += evt.Bonus.ApplyToReputation(reputation);
            await player.SendPacketAsync(player.GenerateFd());
        }

        // A kill earns half a point of dignity, so every second one moves the bar. Which chat line, if any, tells the
        // player is not known yet (#4979), so none is sent.
        private static async Task AwardDignityAsync(PlayerComponentBundle player, byte monsterLevel)
        {
            if (player.Level <= 20 || player.Level >= monsterLevel || player.Dignity >= 100)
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
