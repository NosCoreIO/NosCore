//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.Data.Dto;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Services.ShellOptionService;

public interface IShellOptionService
{
    // Stats and item info read a piece's options from memory, so every piece is given them when it is read in.
    Task AttachAsync(IEnumerable<IItemInstance?> items);

    // Writes the options that changed in play. Part of a character's save, so they are never stored without the level,
    // the materials and the gold that went with them. Throws when they cannot be written, so that save is undone.
    Task StoreChangedAsync(IEnumerable<IItemInstance> items);

    // Empty when the shell has no kind or rarity a shell table covers.
    IReadOnlyList<EquipmentOptionDto> Roll(WearableInstance shell);

    // The same options with values rolled again for the level of the shell they came from.
    IReadOnlyList<EquipmentOptionDto> Reroll(WearableInstance gear, byte shellLevel);

    // Options belong to one instance id: an item handed over under a new id needs its own copy, taken from the
    // original's changed options when those are not stored yet. False when the copy could not be written.
    Task<bool> CopyAsync(Guid fromWearableInstanceId, IItemWithOptions copy);
}
