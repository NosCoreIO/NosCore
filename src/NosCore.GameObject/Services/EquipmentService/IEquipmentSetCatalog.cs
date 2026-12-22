//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Services.EquipmentService;

public interface IEquipmentSetCatalog
{
    /// <summary>Every set those worn pieces, indexed by equipment slot, complete.</summary>
    IEnumerable<WornEquipmentSet> GetWornSets(InventoryItemInstance?[] worn);
}

public sealed record WornEquipmentSet(EquipmentSetDto Set, IReadOnlyList<BCardDto> BCards);
