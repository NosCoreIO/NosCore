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
    // The plain summons among a monster's always active cards belong to its fight, not to its death: a Wiggler
    // calls when it attacks, a beehive when it is hit.
    [UsedImplicitly]
    public sealed class SummonOnDeathHandler(INpcCombatCatalog catalog, ISummonService summonService)
    {
        [UsedImplicitly]
        public Task Handle(EntityDiedEvent evt)
        {
            if (evt.Victim is not MonsterComponentBundle victim || victim.NpcMonster == null || victim.MapInstance == null)
            {
                return Task.CompletedTask;
            }

            return summonService.SummonAsync(victim, catalog.GetNpcBCards(victim.NpcMonster.NpcMonsterVNum)
                .Where(card => !(card.Slot == 0 && card.Effect() is BCardEffect.SummonsSummons or BCardEffect.SummonsSummonningChance)));
        }
    }
}
