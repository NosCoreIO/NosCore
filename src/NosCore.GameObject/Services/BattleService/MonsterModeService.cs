//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.SpeedCalculationService;

namespace NosCore.GameObject.Services.BattleService;

public sealed class MonsterModeService(INpcCombatCatalog catalog, IBuffService buffService,
    ISpeedCalculationService speedCalculationService) : IMonsterModeService, ISingletonService
{
    public async Task TickAsync(MapInstance mapInstance)
    {
        foreach (var monster in mapInstance.EnumerateMonsters())
        {
            if (!monster.IsAlive || monster.NpcMonster is not { AlwaysActive: true } npcMonster)
            {
                continue;
            }

            if (monster.Morph != 0)
            {
                var speed = speedCalculationService.CalculateSpeed(monster);
                if (monster.Speed != speed)
                {
                    monster.Speed = speed;
                }
            }

            var cards = catalog.GetModeBCards(npcMonster.NpcMonsterVNum)
                .Where(c => c.Effect() == BCardEffect.BuffChanceCausing)
                .ToList();
            if (cards.Count == 0 || cards.All(c => buffService.HasBuff(monster, (short)c.SecondData)))
            {
                continue;
            }

            await buffService.InflictCardsAsync(monster, monster, cards);
        }
    }
}
