//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Dto;

namespace NosCore.GameObject.Services.ItemGenerationService.Item;

public interface IItemWithOptions : IItemInstance
{
    // The options live in their own table, so they are read on first use rather than with
    // the instance; null means not read yet.
    List<EquipmentOptionDto>? EquipmentOptions { get; set; }

    // The options were changed in play, so they are written with the character that holds the piece.
    bool HasChangedOptions { get; set; }
}
