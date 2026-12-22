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
    Task<IReadOnlyList<EquipmentOptionDto>> LoadAsync(Guid wearableInstanceId);

    // Stats and item info read a piece's options from memory, so every piece is given them when it is read in.
    Task AttachAsync(IEnumerable<IItemInstance?> items);

    // After its option rows changed.
    Task ReloadAsync(IItemWithOptions piece);

    // Stores these options as the only ones of a piece, together with the piece itself: its row may not be written yet.
    Task ReplaceAsync(IItemWithOptions piece, IReadOnlyCollection<EquipmentOptionDto> options);

    // Empty when the shell has no kind or rarity a shell table covers.
    IReadOnlyList<EquipmentOptionDto> Roll(WearableInstance shell);

    Task SaveAsync(Guid wearableInstanceId, IEnumerable<EquipmentOptionDto> options);

    Task ClearAsync(Guid wearableInstanceId);

    // Puts a shell's options on a piece in place of the piece's own; both keep theirs when it throws.
    Task MoveAsync(Guid shellInstanceId, Guid wearableInstanceId);

    // Options belong to one instance id: an item handed over under a new id needs its own copy.
    // False when the copy could not be written.
    Task<bool> CopyAsync(Guid fromWearableInstanceId, Guid toWearableInstanceId);
}
