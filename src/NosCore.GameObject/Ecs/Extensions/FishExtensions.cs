//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using System.Linq;

namespace NosCore.GameObject.Ecs.Extensions;

// The fish log (the client's encyclopedia of fish) filled at game start: one row per fish, by the
// fish item's first DATA value, then the shown title and the title in effect, as titinfo has them.
public static class FishExtensions
{
    public const int FishLogRows = 100;
    private const byte TitleEntryType = 2;

    public static FishPacket GenerateFishLog(this PlayerComponentBundle player)
    {
        var titles = player.GenerateTitInfo();
        return new FishPacket
        {
            Type = (byte)FishPacketType.Login,
            Rows = Enumerable.Range(0, FishLogRows).Select(index => new FishLogRowSubPacket { Index = (short)index }).ToList(),
            TitleEntryType = TitleEntryType,
            Title = new FishTitleSubPacket { ShownTitleVNum = titles.VisibleTitle, EffectiveTitleVNum = titles.EffectiveTitle }
        };
    }
}
