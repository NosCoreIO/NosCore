//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    // A monster whose HP drops below its mode threshold takes its mode cards, such as a Mokan
    // Warrior's defence at 40% or a Patrol Spy's Run Away! at 20%.
    [UsedImplicitly]
    public sealed class MonsterModeHandler(INpcCombatCatalog catalog, IBuffService buffService)
    {
        [UsedImplicitly]
        public Task Handle(EntityDamagedEvent evt)
        {
            if (evt.Killed || evt.Target is not MonsterComponentBundle { NpcMonster: { HpThreshold: > 0 } npcMonster } monster
                || !monster.IsAlive || !Crossed(evt.HpLeft + evt.Damage, evt.HpLeft, npcMonster.HpThreshold, monster.MaxHp))
            {
                return Task.CompletedTask;
            }

            var cards = catalog.GetModeBCards(npcMonster.NpcMonsterVNum)
                .Where(c => c.Effect() == BCardEffect.BuffChanceCausing)
                .ToList();
            return cards.Count == 0 ? Task.CompletedTask : buffService.InflictCardsAsync(monster, monster, cards);
        }

        private static bool Crossed(long hpBefore, long hpAfter, int percent, long maxHp) =>
            hpBefore * 100 >= percent * maxHp && hpAfter * 100 < percent * maxHp;
    }
}
