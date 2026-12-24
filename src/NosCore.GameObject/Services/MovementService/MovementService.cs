//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Map;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapEntryService;
using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Networking;
using NosCore.Networking.SessionGroup.ChannelMatcher;
using NosCore.Packets.Enumerations;
using NosCore.PathFinder.Interfaces;
using NosCore.Shared.I18N;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MovementService;

public interface IMovementService
{
    Task<WalkResult> WalkAsync(ClientSession session, short x, short y, short speed, byte checksum);

    Task<PortalResult> UsePortalAsync(ClientSession session);

    // The portal UsePortalAsync would take now, without taking it: Ready with that portal, or why not.
    (PortalResult Result, Portal? Portal) FindPortal(ClientSession session);
}

public sealed class MovementService(IHeuristic distanceCalculator, ILogger<MovementService> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage, IGameEventDispatcher gameEvents, IWalkService walkService,
        IMapInstanceAccessorService mapInstanceAccessorService, IMinilandService minilandService, IClock clock,
        IMapChangeService mapChangeService, IBuffService buffService, List<MapTypeMapDto> mapTypeMaps,
        IMapEntryService mapEntryService)
    : IMovementService
{
    // Leaves room for network jitter so it is not counted as a speed hack.
    private const double SpeedDiffAllowed = 1D / 3;

    // Packets of one walk arrive well within this of each other.
    private static readonly Duration SameWalk = Duration.FromMilliseconds(1500);

    // How long after a walk at full speed the client may still claim that speed: its packets sent
    // before the cond with a lower speed reached it are still arriving.
    private static readonly Duration SpeedDropGrace = Duration.FromSeconds(1);

    public async Task<WalkResult> WalkAsync(ClientSession session, short x, short y, short speed, byte checksum)
    {
        var character = session.Character;
        if (character.NoMove || buffService.HasEffect(character, BCardEffect.MoveMovementImpossible))
        {
            return WalkResult.Refused;
        }

        if (character.CastLine != null)
        {
            await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CannotMoveWhileCastingLine));
            return WalkResult.Refused;
        }

        var distance = (int)distanceCalculator.GetDistance((character.PositionX, character.PositionY), (x, y)) - 1;

        var now = clock.GetCurrentInstant();
        var sentBeforeSpeedDrop = speed > character.Speed && speed <= character.EarlierSpeed
            && now < character.EarlierSpeedUntil;
        var walkSpeed = sentBeforeSpeedDrop ? (byte)speed : character.Speed;
        if (walkSpeed < speed)
        {
            logger.LogWarning(
                logLanguage[LogLanguageKey.WALK_DROPPED_SPEED],
                character.Speed, speed, character.VisualId,
                character.PositionX, character.PositionY, x, y);
            return WalkResult.Refused;
        }

        if (distance > walkSpeed / 2)
        {
            logger.LogWarning(
                logLanguage[LogLanguageKey.WALK_DROPPED_DISTANCE],
                distance, walkSpeed / 2, character.VisualId,
                character.PositionX, character.PositionY, x, y, speed);
            return WalkResult.Refused;
        }

        if ((x + y) % 3 % 2 != checksum)
        {
            logger.LogError(logLanguage[LogLanguageKey.WALK_CHECKSUM_INVALID], character.VisualId);
            return WalkResult.Rejected;
        }

        if (speed <= 0)
        {
            logger.LogWarning(
                logLanguage[LogLanguageKey.WALK_DROPPED_NO_SPEED], speed, character.VisualId, x, y);
            return WalkResult.Refused;
        }

        var travelTime = 2500 / speed * distance;
        if (travelTime > 1000 * (SpeedDiffAllowed + 1))
        {
            logger.LogError(logLanguage[LogLanguageKey.SPEED_INVALID], character.VisualId);
            return WalkResult.Rejected;
        }

        var previousMove = character.LastMove;
        if (!walkService.TryStep(character, x, y, walkSpeed))
        {
            logger.LogWarning(
                logLanguage[LogLanguageKey.WALK_DROPPED_UNREACHABLE],
                character.VisualId, x, y, character.PositionX, character.PositionY, character.Speed);
            return WalkResult.Refused;
        }

        // Only a walk at the character's own speed opens the grace, so it cannot renew itself.
        if (!sentBeforeSpeedDrop)
        {
            character.EarlierSpeed = character.Speed;
            character.EarlierSpeedUntil = now + SpeedDropGrace;
        }

        // The position is written before `mv` is broadcast: GenerateMove and every observer
        // read it from the ECS.
        var (fromX, fromY) = now - previousMove < SameWalk
            ? (character.PreviousWalkX, character.PreviousWalkY)
            : (character.PositionX, character.PositionY);
        character.Direction = Facing.Towards(x - fromX, y - fromY, character.Direction);
        character.PreviousWalkX = character.PositionX;
        character.PreviousWalkY = character.PositionY;
        character.PositionX = x;
        character.PositionY = y;
        if (character.MapInstance.Kind.IsOpenWorld)
        {
            character.MapX = x;
            character.MapY = y;
        }

        logger.LogDebug(
            logLanguage[LogLanguageKey.WALK_ACCEPTED],
            character.VisualId, x, y,
            character.PositionX, character.PositionY,
            character.MapX, character.MapY);

        await character.CancelDelayByMovingAsync(now);

        await character.MapInstance.SendPacketAsync(character.GenerateMove(),
            new EveryoneBut(session.ConnectedChannel.Id));

        await gameEvents.RaiseAsync(new CharacterMovedEvent(
            character, character.MapX, character.MapY, character.MapId));
        return WalkResult.Accepted;
    }

    public async Task<PortalResult> UsePortalAsync(ClientSession session)
    {
        var (result, found) = FindPortal(session);
        if (result != PortalResult.Ready || found is not { } portal)
        {
            return result;
        }

        var character = session.Character;
        var leavesInstance = mapInstanceAccessorService.GetMapInstance(portal.SourceMapInstanceId)?.Kind.IsOpenWorld != true;
        var openWorldDestination = mapInstanceAccessorService.GetMapInstance(portal.DestinationMapInstanceId) is { Kind.IsOpenWorld: true } map ? map : null;
        if (!leavesInstance && openWorldDestination != null && !await mapEntryService.CanEnterAsync(session, openWorldDestination.Map.MapId))
        {
            return PortalResult.EntryRefused;
        }

        character.LastPortal = clock.GetCurrentInstant();

        if (leavesInstance && openWorldDestination != null)
        {
            await mapChangeService.ChangeMapAsync(session, character.MapId, character.MapX, character.MapY);
        }
        else
        {
            await mapChangeService.ChangeMapInstanceAsync(session, portal.DestinationMapInstanceId, portal.DestinationX,
                portal.DestinationY);
        }

        return PortalResult.Used;
    }

    public (PortalResult Result, Portal? Portal) FindPortal(ClientSession session)
    {
        var character = session.Character;
        if ((clock.GetCurrentInstant() - character.LastPortal < character.MapInstance.Kind.PortalWait) ||
            (character.LastPortal > character.LastMove))
        {
            return (PortalResult.TooSoon, null);
        }

        var portals = new List<Portal>();
        portals.AddRange(character.MapInstance.Portals);
        portals.AddRange(minilandService
            .GetMinilandPortals(character.CharacterId)
            .Where(s => s.SourceMapInstanceId == character.MapInstanceId));
        var portal = portals.Find(port =>
            distanceCalculator.GetDistance((character.PositionX, character.PositionY), (port.SourceX, port.SourceY))
            <= 2);
        if (portal?.Type == PortalType.Closed)
        {
            return (PortalResult.Locked, portal);
        }

        if (portal == null || portal.DestinationMapInstanceId == default || !IsPortalAccessible(portal.Type))
        {
            return (PortalResult.NoPortal, null);
        }

        if (IsEnemyCitadel(portal.DestinationMapId, character.Faction))
        {
            return (PortalResult.EnemyCitadel, portal);
        }

        return (PortalResult.Ready, portal);
    }

    private bool IsEnemyCitadel(short mapId, FactionType faction)
    {
        var enemyCitadel = faction switch
        {
            FactionType.Angel => MapTypeType.CitadelDemon,
            FactionType.Demon => MapTypeType.CitadelAngel,
            _ => (MapTypeType?)null,
        };
        return enemyCitadel != null && mapTypeMaps.Any(m => m.MapId == mapId && m.MapTypeId == enemyCitadel);
    }

    private static bool IsPortalAccessible(PortalType type) => type switch
    {
        PortalType.MapPortal => true,
        PortalType.TsNormal => true,
        PortalType.Open => true,
        PortalType.Miniland => true,
        PortalType.TsEnd => true,
        PortalType.Exit => true,
        PortalType.Effect => true,
        PortalType.TimeSpace => true,
        PortalType.ShopTeleport => true,
        _ => false,
    };
}
