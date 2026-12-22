//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.WebApi;
using NosCore.Packets.ServerPackets.Relations;
using System.Collections.Generic;

namespace NosCore.GameObject.Services.BlackListService;

public static class BlacklistPackets
{
    public static BlinitPacket GenerateBlinit(IReadOnlyList<CharacterRelationStatus> blacklist)
    {
        var subpackets = new List<BlinitSubPacket?>();
        foreach (var b in blacklist)
        {
            subpackets.Add(new BlinitSubPacket
            {
                RelatedCharacterId = b.CharacterId,
                CharacterName = b.CharacterName
            });
        }
        return new BlinitPacket { SubPackets = subpackets };
    }
}
