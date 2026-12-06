//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.EquipmentService;

namespace NosCore.GameObject.Services.BattleService;

// 70/11 "a %s%% chance that you receive no damage; %s%% of the damage you should have received
// is added to your HP" and 70/12, where that share is deducted from HP instead.
public sealed class DamageAbsorptionService(IBuffService buffService, IEquipmentStatsService equipmentStatsService,
    IRandomProvider random) : IDamageAbsorptionService
{
    public int? Absorb(IAliveEntity target, int damage)
    {
        if (damage <= 0)
        {
            return null;
        }

        var cards = buffService.GetActiveBuffs(target).SelectMany(b => b.BCards)
            .Concat(equipmentStatsService.Resolve(target).BCards ?? [])
            .Where(c => c.Effect() is BCardEffect.AbsorptionAndPowerSkillAddDamageToHp
                or BCardEffect.AbsorptionAndPowerSkillRemoveDamnageFromHp);
        foreach (var card in cards)
        {
            if (card.FirstData <= 0 || random.NextDouble() * 100 >= card.FirstData)
            {
                continue;
            }

            var share = (int)((long)damage * card.SecondData / 100);
            return card.Effect() == BCardEffect.AbsorptionAndPowerSkillAddDamageToHp ? -share : share;
        }

        return null;
    }
}
