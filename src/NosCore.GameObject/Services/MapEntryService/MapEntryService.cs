//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.LandOfLifeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Services.MapEntryService;

public sealed class MapEntryService(IMapInstanceRegistry mapInstances, ILandOfLifeService landOfLifeService) : IMapEntryService, ISingletonService
{
    public IPacket? RefusalFor(PlayerComponentBundle character, short mapId)
    {
        if (mapInstances.GetBaseMapById(mapId)?.Map is not { } map)
        {
            return null;
        }

        if (character.HeroLevel < map.MinimumHeroLevel && !IsAlreadyInside(character, map))
        {
            return I18NPackets.Msgi(MessageType.Default, Game18NConstString.YouMustBeChampionLevelOr, 4, map.MinimumHeroLevel);
        }

        if (map.MaximumHeroLevel is { } maximum && character.HeroLevel > maximum)
        {
            return I18NPackets.Msgi(MessageType.Default, Game18NConstString.LevelTooHigh);
        }

        return landOfLifeService.IsLandOfLife(mapId) && landOfLifeService.RefusalFor(character) is { } reason
            ? I18NPackets.Msgi(MessageType.Default, reason)
            : null;
    }

    public async Task<bool> CanEnterAsync(ClientSession session, short mapId)
    {
        if (RefusalFor(session.Character, mapId) is not { } refusal)
        {
            return true;
        }

        await session.SendPacketAsync(refusal);
        return false;
    }

    // A player who is in the area already, whatever brought them there, can still walk through it.
    private static bool IsAlreadyInside(PlayerComponentBundle character, Map.Map map) =>
        character.MapInstance is { Kind.IsOpenWorld: true } current
        && current.Map.MinimumHeroLevel == map.MinimumHeroLevel
        && current.Map.MaximumHeroLevel == map.MaximumHeroLevel;
}
