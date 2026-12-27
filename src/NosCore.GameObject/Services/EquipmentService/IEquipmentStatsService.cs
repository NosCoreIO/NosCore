//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.SpecialistCardService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.EquipmentService;

public interface IEquipmentStatsService
{
    /// <summary>The sum of the worn equipment, or zeros if nothing is worn.</summary>
    EquipmentStats Resolve(IAliveEntity entity);

    /// <summary>The specialist levels the character's weapon shells and worn effects add to any card they use.</summary>
    SpecialistLevelBoost SpecialistLevelBoost(PlayerComponentBundle character);
}

public readonly record struct EquipmentStats(
    int MinHit,
    int MaxHit,
    int HitRate,
    int CriticalChance,
    int CriticalRate,
    int MainWeaponUpgrade,
    int MinDistance,
    int MaxDistance,
    int DistanceRate,
    int DistanceCriticalChance,
    int DistanceCriticalRate,
    int SecondaryWeaponUpgrade,
    int CloseDefence,
    int DistanceDefence,
    int MagicDefence,
    int DefenceDodge,
    int DistanceDefenceDodge,
    int ArmourUpgrade,
    int ElementRate,
    int FireResistance,
    int WaterResistance,
    int LightResistance,
    int DarkResistance,
    // Raise the entity's maximum rather than feeding CombatStats.
    int Hp,
    int Mp,
    IReadOnlyList<BCardDto> BCards,
    // Kept apart from ElementRate the way CombatStats keeps it, so it can be shown on its own.
    int SpecialistElementRate = 0,
    // The body armour's own share of the defences above, the only part its upgrade raises.
    int ArmourCloseDefence = 0,
    int ArmourDistanceDefence = 0,
    int ArmourMagicDefence = 0,
    // The worn fairy's element is the one a character attacks with.
    ElementType Element = ElementType.Neutral,
    // Effects on "the equipped fairy's element" have nothing to act on without one.
    bool FairyWorn = false,
    // Percentage taken off every skill's MP cost.
    int MpConsumptionDecrease = 0,
    // Points the card adds to the character's own maximum, and the percentage it then raises that by, before anything else counts.
    int SpecialistHp = 0,
    int SpecialistMp = 0,
    int SpecialistHpMpPercent = 0,
    IReadOnlyList<BattleService.Model.RaceDamage>? RaceDamage = null,
    int MapBossDamagePercent = 0,
    BattleService.Model.PvpShellStats PvpShell = default,
    KillRecovery KillRecovery = default,
    // Percentage taken off the dignity a death or a failed instance costs.
    int DignityLossReduction = 0,
    // Flat points added to each regeneration tick while sitting.
    int RestingHpRecovery = 0,
    int RestingMpRecovery = 0,
    // Percentage added to what food and snacks heal.
    int FoodRecoveryPercent = 0,
    // Percentage added to the amount a minigame reward gives its player.
    int MinigameRewardPercent = 0,
    // A monster's blow never breaks a magic wind-up.
    bool UninterruptedCasting = false,
    IReadOnlyList<BattleService.Model.DebuffFamilyResistance>? DebuffFamilyResistances = null,
    // The equipment sets worn whole.
    IReadOnlyList<EquipmentSetDto>? Sets = null)
{
    public static EquipmentStats None => new() { BCards = System.Array.Empty<BCardDto>() };
}
