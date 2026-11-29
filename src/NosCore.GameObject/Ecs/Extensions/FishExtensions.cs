//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using System.Linq;

namespace NosCore.GameObject.Ecs.Extensions;

// The fish log (the client's encyclopedia of fish) filled at game start. Each row is
// "<fish index>.<a>.<b>": the fish index is the fish item's first DATA value in Item.dat (Red
// Sunfish 10403 is 3, Giant Catfish 10433 is 33); a and b are the two values the log keeps per fish,
// which no trace of a fishing session has pinned down yet. All 100 rows are sent, then
// "2 -1.<shown title>.<title in effect>", the same two title vnums titinfo carries.
public static class FishExtensions
{
    public const int FishLogRows = 100;

    public static FishPacket GenerateFishLog(this PlayerComponentBundle player)
    {
        var titles = player.GenerateTitInfo();
        var rows = Enumerable.Range(0, FishLogRows).Select(index => $"{index}.0.0");
        return new FishPacket
        {
            Type = (byte)FishPacketType.Login,
            Body = $"{string.Join(' ', rows)} 2 -1.{titles.VisibleTitle}.{titles.EffectiveTitle}"
        };
    }
}
