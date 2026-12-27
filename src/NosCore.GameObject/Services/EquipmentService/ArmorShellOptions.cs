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
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.EquipmentService;

// What the shell options on an armour add to its wearer.
public static class ArmorShellOptions
{
    public static EquipmentStats Add(EquipmentStats stats, IReadOnlyCollection<EquipmentOptionDto> options,
        List<BCardDto> bcards, List<DebuffFamilyResistance> debuffResistances)
    {
        bcards.AddRange(options.Select(Card).OfType<BCardDto>());
        debuffResistances.AddRange(options.Select(DebuffResistance).OfType<DebuffFamilyResistance>());
        return stats with
        {
            PvpShell = AddPvp(stats.PvpShell, options),
            DignityLossReduction = stats.DignityLossReduction
                + options.Where(o => o.ArmorShell() == ArmorShellOptionType.ReducedDignityLoss).Sum(o => o.Value),
            RestingHpRecovery = stats.RestingHpRecovery
                + options.Where(o => o.ArmorShell() == ArmorShellOptionType.IncreasedHpRecoveryWhileResting).Sum(o => o.Value),
            RestingMpRecovery = stats.RestingMpRecovery
                + options.Where(o => o.ArmorShell() == ArmorShellOptionType.IncreasedMpRecoveryWhileResting).Sum(o => o.Value),
            FoodRecoveryPercent = stats.FoodRecoveryPercent
                + options.Where(o => o.ArmorShell() == ArmorShellOptionType.IncreasedItemRecovery).Sum(o => o.Value),
            MinigameRewardPercent = stats.MinigameRewardPercent
                + options.Where(o => o.ArmorShell() == ArmorShellOptionType.IncreasedMinigameRewards).Sum(o => o.Value),
        };
    }

    private static PvpShellStats AddPvp(PvpShellStats pvp, IReadOnlyCollection<EquipmentOptionDto> options)
    {
        int Sum(ArmorShellOptionType type) => options.Where(o => o.ArmorShell() == type).Sum(o => o.Value);
        var all = Sum(ArmorShellOptionType.PvpDodgeAll);
        return pvp with
        {
            DefenceIncrease = pvp.DefenceIncrease + Sum(ArmorShellOptionType.PvpIncreasedOverallDefence),
            MeleeDodgeChance = pvp.MeleeDodgeChance + Sum(ArmorShellOptionType.PvpDodgeMelee) + all,
            RangedDodgeChance = pvp.RangedDodgeChance + Sum(ArmorShellOptionType.PvpDodgeRanged) + all,
            MagicDodgeChance = pvp.MagicDodgeChance + Sum(ArmorShellOptionType.PvpDodgeMagic) + all,
            ProtectedFromManaDrain = pvp.ProtectedFromManaDrain
                || options.Any(o => o.ArmorShell() == ArmorShellOptionType.PvpProtectionAgainstManaDamage),
        };
    }

    // The card level runs from the slight form to the deadly one. The options that stop at a named
    // form stop at its level: Minor Bleeding 1, Bleeding, Blackout and Freeze 2.
    private static DebuffFamilyResistance? DebuffResistance(EquipmentOptionDto option) => option.ArmorShell() switch
    {
        ArmorShellOptionType.ReducedMinorBleeding => new(DebuffFamily.Bleeding, 1, option.Value),
        ArmorShellOptionType.ReducedBleeding => new(DebuffFamily.Bleeding, 2, option.Value),
        ArmorShellOptionType.ReducedAllBleeding => new(DebuffFamily.Bleeding, byte.MaxValue, option.Value),
        ArmorShellOptionType.ReducedBlackout => new(DebuffFamily.Blackout, 2, option.Value),
        ArmorShellOptionType.ReducedAllBlackouts => new(DebuffFamily.Blackout, byte.MaxValue, option.Value),
        ArmorShellOptionType.ReducedFreeze => new(DebuffFamily.Freeze, 2, option.Value),
        ArmorShellOptionType.ReducedHandOfDeath => new(DebuffFamily.HandOfDeath, byte.MaxValue, option.Value),
        ArmorShellOptionType.ReducedBlind => new(DebuffFamily.Blind, byte.MaxValue, option.Value),
        ArmorShellOptionType.ReducedShock => new(DebuffFamily.Shock, byte.MaxValue, option.Value),
        ArmorShellOptionType.ReducedAllNegativeEffects => new(null, byte.MaxValue, option.Value),
        _ => null,
    };

    private static BCardDto? Card(EquipmentOptionDto option) => EquipmentOptions.Card(option, option.ArmorShell() switch
    {
        ArmorShellOptionType.EnhancedMeleeDefence => BCardEffect.DefenceMeleeIncreased,
        ArmorShellOptionType.EnhancedRangedDefence => BCardEffect.DefenceRangedIncreased,
        ArmorShellOptionType.EnhancedMagicDefence => BCardEffect.DefenceMagicalIncreased,
        ArmorShellOptionType.IncreasedOverallDefence => BCardEffect.DodgeAndDefencePercentDefenceIncreased,
        ArmorShellOptionType.ReducedCriticalChanceReceived => BCardEffect.CriticalReceivingDecreased,
        ArmorShellOptionType.IncreasedFireResistance => BCardEffect.ElementResistanceFireIncreased,
        ArmorShellOptionType.IncreasedWaterResistance => BCardEffect.ElementResistanceWaterIncreased,
        ArmorShellOptionType.IncreasedLightResistance => BCardEffect.ElementResistanceLightIncreased,
        ArmorShellOptionType.IncreasedShadowResistance => BCardEffect.ElementResistanceDarkIncreased,
        ArmorShellOptionType.IncreasedAllResistances => BCardEffect.ElementResistanceAllIncreased,
        ArmorShellOptionType.PvpProtectionAgainstManaDamage => BCardEffect.MaxHpmpMaximumMpIncreased,
        ArmorShellOptionType.IncreasedNaturalHpRecovery => BCardEffect.RecoveryHpRecoveryIncreased,
        ArmorShellOptionType.IncreasedNaturalMpRecovery => BCardEffect.RecoveryMpRecoveryIncreased,
        ArmorShellOptionType.ReducedProductionPointConsumption => BCardEffect.DecreaseProductionPointConsume,
        _ => null,
    });
}
