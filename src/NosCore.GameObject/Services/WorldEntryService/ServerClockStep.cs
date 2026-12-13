//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ServerPackets.UI;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

// The client runs the server's clock from here in its clock window, next to the channel.
public sealed class ServerClockStep(IClock clock) : IWorldEntryStep
{
    public int Order => 2400;

    public Task SendAsync(ClientSession session)
    {
        var now = clock.GetCurrentInstant().InZone(DateTimeZoneProviders.Tzdb.GetSystemDefault()).TimeOfDay;
        return session.SendPacketAsync(new NowTimePacket { Hour = (byte)now.Hour, Minute = (byte)now.Minute, Second = (byte)now.Second });
    }
}
