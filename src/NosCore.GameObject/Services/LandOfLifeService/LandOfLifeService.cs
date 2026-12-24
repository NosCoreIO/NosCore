//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.LandOfLifeService;

public sealed class LandOfLifeService(IClock clock, IMapChangeService mapChangeService, IMapInstanceRegistry mapInstances,
    List<MapTypeMapDto> mapTypeMaps, List<TeleporterDto> teleporters) : ILandOfLifeService, ISingletonService
{
    public const int MinutesPerDay = 120;

    private const int AsgobasExperienceRate = 2;

    private readonly HashSet<short> _lands = mapTypeMaps
        .Where(m => m.MapTypeId == MapTypeType.LandOfLife).Select(m => m.MapId).ToHashSet();

    private readonly DateTimeZone _zone = DateTimeZoneProviders.Tzdb.GetSystemDefault();

    private ZonedDateTime Now => clock.GetCurrentInstant().InZone(_zone);

    // Asgobas hunts every other hour, from one in the morning on. Nobody gets in meanwhile.
    private bool IsAsgobasHunting => Now.Hour % 2 == 1;

    public bool IsLandOfLife(short mapId) => _lands.Contains(mapId);

    public async Task<bool> CanEnterAsync(ClientSession session)
    {
        var character = session.Character;
        Game18NConstString? refusal =
            character.Family == null ? Game18NConstString.LandOfLifeOnlyFamilyMember
            : MinutesLeft(character) <= 0 ? Game18NConstString.YouCannotEnterLandOfLife
            : IsAsgobasHunting ? Game18NConstString.NotAuthorised
            : null;
        if (refusal is not { } reason)
        {
            return true;
        }

        await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, reason));
        return false;
    }

    public Task ShowTimeLeftAsync(ClientSession session) =>
        session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow,
            Game18NConstString.RemainingLandOfLifeTime, 4, MinutesLeft(session.Character)));

    public void RefreshExperienceRate()
    {
        foreach (var land in _lands.Select(mapInstances.GetBaseMapById).OfType<MapInstance>())
        {
            land.XpRate = IsAsgobasHunting ? AsgobasExperienceRate : 1;
        }
    }

    public async Task SpendMinuteAsync(ClientSession session)
    {
        var character = session.Character;
        if (character.MapInstance is not { Kind.IsOpenWorld: true } map || !IsLandOfLife(map.Map.MapId))
        {
            return;
        }

        var left = MinutesLeft(character) - 1;
        if (left >= 0)
        {
            var now = clock.GetCurrentInstant();
            character.Update((ref LandOfLifeTimeComponent time) => time = new LandOfLifeTimeComponent(MinutesPerDay - left, now));
        }

        if (left > 0 || !character.IsAlive || Portal(map.Map.MapId) is not { } portal)
        {
            return;
        }

        await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.MustLeaveLandOfLife));
        await mapChangeService.ChangeMapAsync(session, portal.MapId, portal.X, portal.Y,
            I18NPackets.Msgi(MessageType.Default, Game18NConstString.OutOfLandofLife));
    }

    private int MinutesLeft(PlayerComponentBundle character) =>
        character.LandOfLifeResetAt.InZone(_zone).Date == Now.Date ? MinutesPerDay - character.LandOfLifeMinutes : MinutesPerDay;

    // The cell of the person whose menu leads to the land.
    private (short MapId, short X, short Y)? Portal(short landMapId)
    {
        if (teleporters.Find(t => t.MapId == landMapId) is not { } way)
        {
            return null;
        }

        foreach (var map in mapInstances.GetAll().Where(m => m.Kind.IsOpenWorld))
        {
            if (map.FindNpc(n => n.VisualId == way.MapNpcId) is { } npc)
            {
                return (map.Map.MapId, npc.PositionX, npc.PositionY);
            }
        }

        return null;
    }
}
