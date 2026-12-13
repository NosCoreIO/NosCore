//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;

namespace NosCore.GameObject.Services.TattooSwitchService;

public interface ITattooSwitchService
{
    // Replaces a worn tattoo with another skill, keeping its level, and spends the switch item.
    // Returns the packets to send the character.
    Task<IReadOnlyList<IPacket>> SwitchAsync(PlayerComponentBundle character, TattooChangeType type, short tattooVNum, short? choice);
}
