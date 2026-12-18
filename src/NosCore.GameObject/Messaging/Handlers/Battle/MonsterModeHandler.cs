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
using NosCore.GameObject.Services.SpeedCalculationService;
using NosCore.Networking;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    // A monster whose HP drops below its mode threshold takes its mode cards, such as a Mokan
    // Warrior's defence at 40% or a Patrol Spy's Run Away! at 20%. One with a c_mode look, such as a
    // Wiggler, switches to it there, shows it to players arriving later, and drops it again as it dies.
    [UsedImplicitly]
    public sealed class MonsterModeHandler(INpcCombatCatalog catalog, IBuffService buffService,
        ISpeedCalculationService speedCalculationService)
    {
        [UsedImplicitly]
        public async Task Handle(EntityDamagedEvent evt)
        {
            if (evt.Target is not MonsterComponentBundle { NpcMonster: { } npcMonster } monster)
            {
                return;
            }

            if (evt.Killed)
            {
                if (monster.Morph != 0)
                {
                    monster.Morph = 0;
                    monster.Speed = speedCalculationService.CalculateSpeed(monster);
                    await monster.MapInstance.SendPacketAsync(LookPacket(monster, -1));
                }

                return;
            }

            if (npcMonster.HpThreshold <= 0)
            {
                return;
            }

            if (!monster.IsAlive || !Crossed(evt.HpBefore, evt.HpLeft, npcMonster.HpThreshold, monster.MaxHp))
            {
                return;
            }

            if (npcMonster.CModeVNum > 0)
            {
                monster.Morph = npcMonster.CModeVNum;
                monster.Speed = speedCalculationService.CalculateSpeed(monster);
                await monster.MapInstance.SendPacketAsync(LookPacket(monster, npcMonster.CModeVNum));
            }

            var cards = catalog.GetModeBCards(npcMonster.NpcMonsterVNum)
                .Where(c => c.Effect() == BCardEffect.BuffChanceCausing)
                .ToList();
            if (cards.Count > 0)
            {
                await buffService.InflictCardsAsync(monster, monster, cards);
            }
        }

        private static CModePacket LookPacket(MonsterComponentBundle monster, int look) => new()
        {
            VisualType = VisualType.Monster,
            VisualId = monster.VisualId,
            Morph = look,
        };

        private static bool Crossed(long hpBefore, long hpAfter, int percent, long maxHp) =>
            hpBefore * 100 >= percent * maxHp && hpAfter * 100 < percent * maxHp;
    }
}
