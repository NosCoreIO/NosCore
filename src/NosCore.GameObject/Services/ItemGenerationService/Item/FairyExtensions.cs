//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using NosCore.Data.Dto;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.ItemGenerationService.Item;

public static class FairyExtensions
{
    public static bool IsFairy([NotNullWhen(true)] this IItemInstance? item) =>
        item is WearableInstance { Item.EquipmentSlot: EquipmentType.Fairy };

    // The windows and the item info both list the option of the last level first, and the client answers
    // with a place in that list.
    public static IReadOnlyList<EquipmentOptionDto> OptionsNewestFirst(this IItemWithOptions fairy) =>
        (fairy.EquipmentOptions ?? []).OrderByDescending(o => o.Position).ToList();
}
