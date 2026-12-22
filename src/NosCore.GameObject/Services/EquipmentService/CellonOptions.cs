//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.EquipmentService;

// What the cellons set in a necklace, ring or bracelet add to its wearer.
public static class CellonOptions
{
    public static EquipmentStats Add(EquipmentStats stats, IReadOnlyCollection<EquipmentOptionDto> options, List<BCardDto> bcards)
    {
        bcards.AddRange(options.Select(Card).OfType<BCardDto>());
        return stats with
        {
            MpConsumptionDecrease = stats.MpConsumptionDecrease
                + options.Where(o => o.Cellon() == CellonType.MpConsumption).Sum(o => o.Value),
        };
    }

    // MP consumption has no effect card: it is read straight off the gear when a skill is paid for.
    private static BCardDto? Card(EquipmentOptionDto option) => EquipmentOptions.Card(option, option.Cellon() switch
    {
        CellonType.Hp => BCardEffect.MaxHpmpMaximumHpIncreased,
        CellonType.Mp => BCardEffect.MaxHpmpMaximumMpIncreased,
        CellonType.HpRecovery => BCardEffect.RecoveryHpRecoveryIncreased,
        CellonType.MpRecovery => BCardEffect.RecoveryMpRecoveryIncreased,
        CellonType.CriticalDamageDecrease => BCardEffect.CriticalDamageFromCriticalDecreased,
        _ => null,
    });
}
