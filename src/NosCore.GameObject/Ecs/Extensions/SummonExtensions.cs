//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Arch.Core;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Ecs.Extensions;

public static class SummonExtensions
{
    public static SummonerComponent? Summon(this IAliveEntity entity) =>
        entity switch
        {
            MonsterComponentBundle monster => monster.World.TryGetComponent<SummonerComponent>(monster.Entity),
            NpcComponentBundle npc => npc.World.TryGetComponent<SummonerComponent>(npc.Entity),
            _ => null,
        };

    public static bool IsSummoned(this IAliveEntity entity) => entity.Summon() != null;

    // Players, NPCs, pets and partners stand on one side and monsters on the other, apart from a
    // monster summoned to fight beside one of them.
    public static bool FightsForPlayers(this IAliveEntity entity) => entity.VisualType switch
    {
        VisualType.Player or VisualType.Npc => true,
        _ => entity.Summon() is { FightsForPlayers: true },
    };

    // A summon's blows count as its summoner's.
    public static Entity CreditedHandle(this IAliveEntity entity) =>
        entity.Summon() is { } summon ? summon.Summoner : entity.Entity;

    // Null once the summoner has left the summon's map.
    public static IAliveEntity? Summoner(this MonsterComponentBundle monster) => Summoner(monster, monster.World);

    public static IAliveEntity? Summoner(this NpcComponentBundle npc) => Summoner(npc, npc.World);

    private static IAliveEntity? Summoner(IAliveEntity entity, MapWorld world)
    {
        if (entity.Summon() is not { } summon || !world.IsAlive(summon.Summoner))
        {
            return null;
        }

        var handle = summon.Summoner;
        return world.TryGetComponent<EntityIdentityComponent>(handle)?.VisualType switch
        {
            VisualType.Player => new PlayerComponentBundle(handle, world),
            VisualType.Monster => new MonsterComponentBundle(handle, world),
            VisualType.Npc when world.HasComponent<MateStateComponent>(handle) => new MateComponentBundle(handle, world),
            VisualType.Npc => new NpcComponentBundle(handle, world),
            _ => null,
        };
    }

    // The character a player, a pet or partner, or a player's summon acts for.
    public static long? ControllingCharacterId(this IAliveEntity? entity) => entity switch
    {
        PlayerComponentBundle player => player.CharacterId,
        MateComponentBundle mate => mate.OwnerId,
        MonsterComponentBundle monster => monster.Summoner().ControllingCharacterId(),
        NpcComponentBundle npc => npc.Summoner().ControllingCharacterId(),
        _ => null,
    };

    // Null when that character is not logged in.
    public static PlayerComponentBundle? ControllingPlayer(this IAliveEntity? entity, ISessionRegistry sessions) =>
        entity is PlayerComponentBundle player ? player : sessions.Character(entity.ControllingCharacterId());

    // Null once the owner has left the mate's map.
    public static PlayerComponentBundle? OwnerOnMap(this MateComponentBundle mate) =>
        mate.World.IsAlive(mate.OwnerHandle) ? new PlayerComponentBundle(mate.OwnerHandle, mate.World) : null;

    public static PlayerComponentBundle? Owner(this MateComponentBundle mate, ISessionRegistry sessions) =>
        sessions.Character(mate.OwnerId);

    public static PlayerComponentBundle? Character(this ISessionRegistry sessions, long? characterId) =>
        characterId is { } id && sessions.GetSessionByCharacterId(id) is { } session
            && session.TryGetCharacter(out var character)
                ? character
                : null;
}
