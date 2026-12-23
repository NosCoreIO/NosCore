//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ServerPackets.Inventory;

namespace NosCore.GameObject.Services.RuneService;

public interface IRuneEffectService
{
    // What the runes of a worn piece do; nothing while it is damaged.
    IReadOnlyList<BCardDto> GetEffects(WearableInstance gear);

    List<EInfoRuneSubPacket> Describe(WearableInstance gear);

    // The rune the last carving added or raised.
    EInfoRuneSubPacket? DescribeNewest(WearableInstance gear);
}
