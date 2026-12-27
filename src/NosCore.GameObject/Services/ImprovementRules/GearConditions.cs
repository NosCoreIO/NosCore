//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Dto;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.UpgradeService;

namespace NosCore.GameObject.Services.ImprovementRules
{
    public static class GearConditions
    {
        public static readonly IReadOnlyList<GearCondition> All = Enum.GetValues<GearCondition>();

        public static IEnumerable<GearCondition> ConditionsFor(this IItemInstance piece, long characterId) =>
            All.Where(condition => piece.Is(condition, characterId));

        public static bool Is(this IItemInstance piece, GearCondition condition, long characterId) => condition switch
        {
            GearCondition.LookChanged => piece is WearableInstanceDto { AppearanceVNum: not null },
            GearCondition.Timed => piece.Item.ItemValidTime != 0,
            GearCondition.Limited => piece.IsLimited,
            GearCondition.Untradable => !piece.IsTradable(),
            GearCondition.Unbound => piece.BoundCharacterId is null,
            GearCondition.Ordinary => !piece.Item.IsHeroic,
            GearCondition.BoundToAnother => piece.IsBoundToAnother(characterId),
            GearCondition.PartnerGear => piece.Item.IsPartnerGear(),
            GearCondition.Champion => piece.Item.IsHeroic,
            GearCondition.FixedLevel => piece is WearableInstanceDto { IsFixed: true },
            GearCondition.SoulDestroyed => piece is SpecialistInstance { Rare: SpecialistCardOperation.DestroyedSoulRare },
            GearCondition.RuneDamaged => piece is WearableInstanceDto { IsRuneDamaged: true },
            GearCondition.RuneDissolved => piece is WearableInstanceDto { IsRuneDissolved: true },
            GearCondition.ShellDissolved => piece is WearableInstanceDto { IsShellDissolved: true },
            GearCondition.Overcharged => piece is WearableInstanceDto { IsOvercharged: true },
            GearCondition.Restored => piece is WearableInstanceDto { IsRestored: true },
            GearCondition.EffectLocked => piece is IItemWithOptions { EquipmentOptions: { } options } && options.Any(o => o.IsLocked),
            GearCondition.HasOptions => piece is IItemWithOptions { EquipmentOptions.Count: > 0 },
            GearCondition.HasRunes => piece is WearableInstanceDto { Runes.Count: > 0 },
            GearCondition.CombinesOnlyWithItself => piece.Item.CombinesOnlyWithItself,
            _ => throw new ArgumentOutOfRangeException(nameof(condition), condition, null),
        };
    }
}
