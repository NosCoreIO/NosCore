//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    // A monster whose death cards hold an explosion (BCard 29/21) takes everyone near it along: Lanetan,
    // Thousand-Year-Old Potato.
    [UsedImplicitly]
    public sealed class ExplodeOnDeathHandler(INpcCombatCatalog catalog, IExplosionService explosions)
    {
        [UsedImplicitly]
        public Task Handle(EntityDiedEvent evt)
        {
            if (evt.Victim is not MonsterComponentBundle { NpcMonster: { } monster } victim)
            {
                return Task.CompletedTask;
            }

            foreach (var card in catalog.GetDeathBCards(monster.NpcMonsterVNum)
                .Where(card => card.Effect() == BCardEffect.SpecialDamageAndExplosionsExplosionCauses))
            {
                // The kill and its rewards do not wait for the explosion.
                using (ExecutionContext.SuppressFlow())
                {
                    _ = Task.Run(() => explosions.ExplodeAfterDeathAsync(victim, card.FirstData,
                        BattleStatsProvider.ScaleSecondByLevel(card, victim.Level)));
                }
            }

            return Task.CompletedTask;
        }
    }
}
