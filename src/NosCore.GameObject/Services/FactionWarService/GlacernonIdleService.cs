//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.FactionWarService;

public sealed class GlacernonIdleService(IClock clock, IMapChangeService mapChangeService, List<TeleporterDto> teleporters)
    : IGlacernonIdleService, ISingletonService
{
    public static readonly Duration IdleLimit = Duration.FromMinutes(60);

    // Leaving Glacernon reconnects the client, which would drop the notice at once.
    public static readonly Duration NoticeTime = Duration.FromSeconds(5);

    // No trace shows when the client is warned, so these are a guess. The last one is the notice itself.
    private static readonly int[] MinutesLeftWarnings = [0, 1, 5, 10, 30];

    private readonly TeleporterDto? _wayBack = teleporters.Find(t => t.Runner == NrunRunnerType.ReturnFromGlacernon);

    public async Task CheckAsync(ClientSession session)
    {
        var character = session.Character;
        var now = clock.GetCurrentInstant();
        if (character.MapInstance is not { IsAct4: true, Kind.IsOpenWorld: true } || character.GlacernonIdleSince is not { } since)
        {
            Instant? start = character.MapInstance is { IsAct4: true, Kind.IsOpenWorld: true } ? now : null;
            character.Update((ref GlacernonStayComponent stay) => stay = new GlacernonStayComponent(start, null));
            return;
        }

        var left = IdleLimit - (now - since);
        if (left <= -NoticeTime && character is { GlacernonWarnedMinutes: 0, IsAlive: true } && _wayBack is { } way)
        {
            await mapChangeService.ChangeMapAsync(session, way.MapId, way.MapX, way.MapY);
            return;
        }

        var due = MinutesLeftWarnings.Where(m => left <= Duration.FromMinutes(m)).Select(m => (int?)m).FirstOrDefault();
        if (due is not { } minutes || due == character.GlacernonWarnedMinutes)
        {
            return;
        }

        character.GlacernonWarnedMinutes = due;
        await character.SendPacketAsync(minutes == 0
            ? I18NPackets.Msgi(MessageType.Default, Game18NConstString.YouWillBeKickedOutOf)
            : I18NPackets.Msgi(MessageType.Default, Game18NConstString.IfYouDonTEarnAny, 4, minutes));
    }
}
