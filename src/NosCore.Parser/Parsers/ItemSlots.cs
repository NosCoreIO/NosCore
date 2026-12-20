//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Packets.Enumerations;

namespace NosCore.Parser.Parsers
{
    // Items whose slot is set here rather than read from their INDEX row.
    public static class ItemSlots
    {
        public static readonly IReadOnlyDictionary<short, EquipmentType> ByVNum = new Dictionary<short, EquipmentType>()
            .WithRange(4101, 4105, EquipmentType.MainWeapon);
    }
}
