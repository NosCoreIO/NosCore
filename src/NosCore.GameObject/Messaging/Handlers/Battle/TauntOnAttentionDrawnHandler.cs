//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.PathFinder.Interfaces;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    // A monster comes when its bearer stands where it would notice an enemy. A peaceful one comes only from a fight.
    [UsedImplicitly]
    public sealed class TauntOnAttentionDrawnHandler(IAggroService aggroService, IHeuristic distanceCalculator)
    {
        [UsedImplicitly]
        public Task Handle(AttentionDrawnEvent evt)
        {
            var bearer = evt.Bearer;
            if (!bearer.IsAlive || bearer.MapInstance is not { } map)
            {
                return Task.CompletedTask;
            }

            foreach (var monster in map.EnumerateMonsters())
            {
                if (distanceCalculator.GetDistance((monster.PositionX, monster.PositionY), (bearer.PositionX, bearer.PositionY))
                        <= Math.Max(monster.NpcMonster.NoticeRange, (short)1)
                    && Hostility.CanAttack(monster, bearer)
                    && (monster.IsHostile || aggroService.Current(monster).HasTarget))
                {
                    aggroService.TurnOn(monster, bearer);
                }
            }

            return Task.CompletedTask;
        }
    }
}
