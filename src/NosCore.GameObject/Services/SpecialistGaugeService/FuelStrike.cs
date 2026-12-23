//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.SpecialistGaugeService;

// Without enough fuel for a line, the skill lands without it and spends nothing.
internal static class FuelStrike
{
    public static GaugeStrike Prepare(SkillInfo skill, int fuel, ICardCatalog cards)
    {
        var strike = new GaugeStrike(skill);
        foreach (var line in skill.BCards)
        {
            strike = line.Effect() switch
            {
                BCardEffect.FrozenDebuffAllFuelConsumedForHp when line.FirstData > 0 => Refuel(strike, line, fuel),
                _ when line.FirstData > fuel - strike.Cost => strike,
                BCardEffect.FuelPointsSpentForDamage => new GaugeStrike(
                    strike.Skill with { DamagePercent = GaugeStrike.Raise(strike.Skill.DamagePercent, line.SecondData) },
                    strike.Cost + line.FirstData),
                BCardEffect.FuelPointsConsumeForDefencePierce => new GaugeStrike(
                    strike.Skill with { DefenceIgnoredPercent = strike.Skill.DefenceIgnoredPercent + line.SecondData },
                    strike.Cost + line.FirstData),
                BCardEffect.FuelPointsConsumeForEffect or BCardEffect.FuelPointsLoseForEffectOnTarget => new GaugeStrike(
                    strike.Skill with
                    {
                        BCards =
                        [
                            .. strike.Skill.BCards.Where(given => !cards.IsInFamilyOf(given, line)),
                            GaugeStrike.Turn(line, BCardEffect.BuffChanceCausing, 100, line.SecondData),
                        ],
                    },
                    strike.Cost + line.FirstData),
                _ => strike,
            };
        }

        return strike;
    }

    private static GaugeStrike Refuel(GaugeStrike strike, BCardDto line, int fuel) => new(
        strike.Skill with
        {
            BCards =
            [
                .. strike.Skill.BCards,
                GaugeStrike.Turn(line, BCardEffect.RecoveryAndDamagePercentHpRecovered, fuel / line.FirstData * line.SecondData),
            ],
        }, fuel);
}
