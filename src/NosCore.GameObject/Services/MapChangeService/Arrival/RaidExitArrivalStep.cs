//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations.Character;
using NosCore.Networking;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Mates;

namespace NosCore.GameObject.Services.MapChangeService.Arrival;

// A player who leaves a raid has every skill of their pet and partner ready again.
public sealed class RaidExitArrivalStep(IClock clock) : IMapArrivalStep
{
    private const short EverySlot = -1;

    public int Order => 210;

    public async Task SendAsync(MapArrival arrival)
    {
        if (!arrival.From.Kind.ReadiesMateSkillsOnLeaving || arrival.To.Kind.ReadiesMateSkillsOnLeaving)
        {
            return;
        }

        var now = clock.GetCurrentInstant();
        foreach (var mate in arrival.TeamMates)
        {
            var cooling = mate.Entity?.PendingResets.Where(s => s.Value > now).Select(s => (short)s.Key).Order().ToList() ?? [];
            mate.SkillsReadyAt.Clear();
            mate.Entity?.PendingResets.Clear();
            if (mate.MateType == MateType.Pet)
            {
                await arrival.Session.SendPacketAsync(new PetsrPacket { Slot = EverySlot });
                continue;
            }

            foreach (var slot in cooling)
            {
                await arrival.Session.SendPacketAsync(new PsrPacket { Type = slot });
            }
        }
    }
}
