//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Dto;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Services.ShellOptionService;

// Champion weapons and armour carry shell options of their own, rolled with their rarity.
public interface IChampionOptionService
{
    // Leaves gear that rolls none as it is: ordinary gear, partner gear and gear without a rarity.
    void RollFor(WearableInstance gear);

    // The same options with new values.
    IReadOnlyList<EquipmentOptionDto> Reroll(WearableInstance gear);
}
