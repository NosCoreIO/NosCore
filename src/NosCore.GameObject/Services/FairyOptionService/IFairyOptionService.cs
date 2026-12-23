//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Dto;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Services.FairyOptionService;

public interface IFairyOptionService
{
    // The options the fairy has one level up: those it has and a new one of a type it lacks.
    IReadOnlyList<EquipmentOptionDto> RollNext(WearableInstance fairy);

    // The fairy's options with another rank and value each, except the locked one and the one at keptPosition.
    IReadOnlyList<EquipmentOptionDto> Reroll(WearableInstance fairy, byte? keptPosition);
}
