//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.Algorithm.FairyUpgradeService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Services.EquipmentService;

// What the options of an upgraded fairy add to its wearer.
public static class FairyOptions
{
    private const int ResistedDebuffLevel = 4;

    public static EquipmentStats Add(EquipmentStats stats, IReadOnlyCollection<EquipmentOptionDto> options, List<BCardDto> bcards)
    {
        bcards.AddRange(options.Select(Card).OfType<BCardDto>());
        var resistances = options.Where(o => o.Fairy() == FairyOptionType.PvpEnemyResistancesReduced).Sum(o => o.Value);
        return stats with
        {
            PvpShell = stats.PvpShell with
            {
                EnemyFireResistance = stats.PvpShell.EnemyFireResistance - resistances,
                EnemyWaterResistance = stats.PvpShell.EnemyWaterResistance - resistances,
                EnemyLightResistance = stats.PvpShell.EnemyLightResistance - resistances,
                EnemyDarkResistance = stats.PvpShell.EnemyDarkResistance - resistances,
            },
        };
    }

    private static BCardDto? Card(EquipmentOptionDto option)
    {
        if (option.Fairy() == FairyOptionType.DebuffResistance)
        {
            var never = BCardEffect.DebuffResistanceNeverBadEffectChance;
            return new BCardDto
            {
                Type = never.Type(), SubType = never.SubType(), FirstData = -ResistedDebuffLevel, SecondData = option.Value
            };
        }

        return EquipmentOptions.Card(option, option.Fairy() switch
        {
            FairyOptionType.HpIncreased => BCardEffect.MaxHpmpMaximumHpIncreased,
            FairyOptionType.MpIncreased => BCardEffect.MaxHpmpMaximumMpIncreased,
            FairyOptionType.HpIncreasedPercent => BCardEffect.MaxHpmpIncreasesMaximumHp,
            FairyOptionType.MpIncreasedPercent => BCardEffect.MaxHpmpIncreasesMaximumMp,
            FairyOptionType.CriticalDamageTakenReduced => BCardEffect.CriticalDamageFromCriticalDecreased,
            FairyOptionType.CriticalChanceTakenReduced => BCardEffect.CriticalReceivingDecreased,
            FairyOptionType.DefenceIncreased => BCardEffect.DefenceAllIncreased,
            FairyOptionType.DefenceIncreasedPercent => BCardEffect.DodgeAndDefencePercentDefenceIncreased,
            FairyOptionType.CriticalDamageIncreased => BCardEffect.CriticalDamageIncreased,
            FairyOptionType.CriticalChanceIncreased => BCardEffect.CriticalInflictingIncreased,
            FairyOptionType.ExperienceIncreased => BCardEffect.ItemExpIncreased,
            FairyOptionType.HeroExperienceIncreased => BCardEffect.IncreaseHeroXpReceived,
            FairyOptionType.PvpDamageTakenReduced => BCardEffect.LeonaPassiveSkillDefenceIncreasedInPvp,
            FairyOptionType.PvpAttackIncreased => BCardEffect.LeonaPassiveSkillAttackIncreasedInPvp,
            FairyOptionType.ResistancesIncreased => BCardEffect.ElementResistanceAllIncreased,
            FairyOptionType.FairyElementIncreased => BCardEffect.IncreaseFairyElement,
            FairyOptionType.AttackIncreased => BCardEffect.AttackPowerAllAttacksIncreased,
            FairyOptionType.AttackIncreasedPercent => BCardEffect.IncreaseAllAttack,
            FairyOptionType.GoldIncreased => BCardEffect.ItemIncreaseEarnedGold,
            _ => null,
        });
    }
}
