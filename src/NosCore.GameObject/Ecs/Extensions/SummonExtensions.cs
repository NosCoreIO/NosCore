//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Arch.Core;
using NodaTime;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Networking;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Ecs.Extensions;

public static class SummonExtensions
{
    public static SummonerComponent? Summon(this IAliveEntity entity) =>
        entity is MonsterComponentBundle monster ? monster.World.TryGetComponent<SummonerComponent>(monster.Entity) : null;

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
    public static IAliveEntity? Summoner(this MonsterComponentBundle monster)
    {
        if (monster.Summon() is not { } summon || !monster.World.IsAlive(summon.Summoner))
        {
            return null;
        }

        var world = monster.World;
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

    // The living companion a character's specialist brought out, if it is on the character's map.
    public static MonsterComponentBundle? Companion(this PlayerComponentBundle character) =>
        character.MapInstance?.EcsWorld is { } world && CompanionSystem.LivingCompanionOf(world, character.CharacterId) is { } entity
            ? new MonsterComponentBundle(entity, world)
            : null;

    public static bool IsCompanion(this IAliveEntity entity) =>
        entity is MonsterComponentBundle monster && monster.World.HasComponent<CompanionComponent>(monster.Entity);

    public static async Task<MonsterComponentBundle> SpawnAllyAsync(this MapInstance map, IAliveEntity summoner, NpcMonsterDto npcMonster,
        short x, short y, Instant? disappearsAt = null, bool isMoving = false, Action<MonsterComponentBundle>? prepare = null)
    {
        var monster = map.SpawnMonster(npcMonster, x, y, isMoving);
        monster.Level = summoner.Level;
        monster.World.AddComponent(monster.Entity, new SummonerComponent(summoner.Entity, summoner.FightsForPlayers(), disappearsAt));
        prepare?.Invoke(monster);
        await map.SendPacketAsync(monster.GenerateIn());
        return monster;
    }

    // The character a player, a pet or partner, or a player's summon acts for.
    public static long? ControllingCharacterId(this IAliveEntity? entity) => entity switch
    {
        PlayerComponentBundle player => player.CharacterId,
        MateComponentBundle mate => mate.OwnerId,
        MonsterComponentBundle monster => monster.Summoner().ControllingCharacterId(),
        _ => null,
    };

    // Null when that character is not logged in.
    public static PlayerComponentBundle? ControllingPlayer(this IAliveEntity? entity, ISessionRegistry sessions) =>
        entity is PlayerComponentBundle player ? player : sessions.Character(entity.ControllingCharacterId());

    public static PlayerComponentBundle? Owner(this MateComponentBundle mate, ISessionRegistry sessions) =>
        sessions.Character(mate.OwnerId);

    public static PlayerComponentBundle? Character(this ISessionRegistry sessions, long? characterId) =>
        characterId is { } id && sessions.GetSessionByCharacterId(id) is { } session
            && session.TryGetCharacter(out var character)
                ? character
                : null;
}
