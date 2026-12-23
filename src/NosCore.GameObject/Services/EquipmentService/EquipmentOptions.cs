//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Services.EquipmentService;

public static class EquipmentOptions
{
    // Cellons on jewellery and shells on weapons and armour share one store of options per instance.
    public static List<EquipmentOptionDto> Of(WearableInstance piece) => piece.EquipmentOptions ?? [];

    // An option that is a plain effect becomes that effect's card with the option's value.
    public static BCardDto? Card(EquipmentOptionDto option, BCardEffect? effect) =>
        effect is { } e
            ? new BCardDto { Type = e.Type(), SubType = e.SubType(), FirstData = option.Value }
            : null;
}
