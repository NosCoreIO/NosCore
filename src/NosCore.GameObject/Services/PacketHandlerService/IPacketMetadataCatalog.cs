//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Attributes;
using System;
using System.Collections.Generic;

namespace NosCore.GameObject.Services.PacketHandlerService
{
    // The attributes of every handled packet, read at compile time by NosCore.DiGenerator.
    public interface IPacketMetadataCatalog
    {
        PacketHeaderAttribute? GetHeader(Type packetType);

        IReadOnlyList<RefusedWhileAttribute> GetRefusals(Type packetType);
    }
}
