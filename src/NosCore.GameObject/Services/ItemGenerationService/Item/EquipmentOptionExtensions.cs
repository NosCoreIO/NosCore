//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.FairyUpgradeService;
using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Dto;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.ItemGenerationService.Item
{
    public static class EquipmentOptionExtensions
    {
        public static EquipmentOptionDto CopyFor(this EquipmentOptionDto option, Guid wearableInstanceId) => new()
        {
            Id = Guid.NewGuid(),
            WearableInstanceId = wearableInstanceId,
            Level = option.Level,
            Type = option.Type,
            Value = option.Value,
            Position = option.Position,
            IsLocked = option.IsLocked,
        };

        public static void ChangeOptions(this IItemWithOptions piece, IEnumerable<EquipmentOptionDto> options)
        {
            piece.EquipmentOptions = options.ToList();
            piece.HasChangedOptions = true;
        }

        // One column holds the option of a fairy, a cellon, a weapon shell or an armour shell; the item it sits on says which.
        public static FairyOptionType Fairy(this EquipmentOptionDto option) => (FairyOptionType)option.Type;

        public static CellonType Cellon(this EquipmentOptionDto option) => (CellonType)option.Type;

        public static WeaponShellOptionType WeaponShell(this EquipmentOptionDto option) => (WeaponShellOptionType)option.Type;

        public static ArmorShellOptionType ArmorShell(this EquipmentOptionDto option) => (ArmorShellOptionType)option.Type;
    }
}
