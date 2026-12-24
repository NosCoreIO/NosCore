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
    // A death card of type 41/51 calls a kind of monster out of its mode: a Ginseng Pot, Ginseng.
    [UsedImplicitly]
    public sealed class ModeCallOnDeathHandler(INpcCombatCatalog catalog, IMonsterModeService modes)
    {
        [UsedImplicitly]
        public Task Handle(EntityDiedEvent evt)
        {
            if (evt.Victim is not MonsterComponentBundle { NpcMonster: { } monster } victim)
            {
                return Task.CompletedTask;
            }

            foreach (var card in catalog.GetDeathBCards(monster.NpcMonsterVNum)
                .Where(card => card.Effect() == BCardEffect.ModeOccuringChance))
            {
                // The kill and its rewards do not wait for the call.
                using (ExecutionContext.SuppressFlow())
                {
                    _ = Task.Run(() => modes.CallAfterDeathAsync(victim, (short)card.SecondData));
                }
            }

            return Task.CompletedTask;
        }
    }
}
