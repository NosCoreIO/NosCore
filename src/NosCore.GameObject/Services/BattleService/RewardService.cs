//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Arch.Core;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.KillRewards;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Networking;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.BattleService;

public sealed class RewardService(
    IKillExperienceService experience,
    ILootBonusService lootBonus,
    IEnumerable<IKillLoot> loot,
    IRandomProvider random,
    ISessionRegistry sessionRegistry) : IRewardService
{
    private readonly IKillLoot[] lootInOrder = loot.OrderBy(l => l.Order).ToArray();

    public async Task DistributeAsync(IAliveEntity victim, IAliveEntity? killer, IReadOnlyDictionary<Entity, int> hitSnapshot,
        long? firstHitCharacterId = null)
    {
        try
        {
            // A summon fighting beside a player is worth nothing to whoever brings it down.
            if (victim is not INonPlayableEntity npc || victim.IsSummoned()
                || npc.NpcMonster is not { } mob || victim.MapInstance is not { } mapInstance)
            {
                return;
            }

            var totalDamage = hitSnapshot.Values.Sum();
            if (totalDamage <= 0)
            {
                return;
            }

            var kill = new MonsterKill(victim, mob, mapInstance, hitSnapshot, totalDamage, firstHitCharacterId);
            // Kills are rewarded in parallel; each one's experience goes in on the map, so two
            // kills credited to one player at once neither lose experience nor level up twice.
            await mapInstance.Executor.RunAsync(() => experience.AwardAsync(kill));

            var lootOwner = FindFirstHitter(victim, firstHitCharacterId) ?? FindTopDamageDealer(kill);
            var (doubleChance, noDropChance) = lootOwner is { } hunter ? lootBonus.DropChances(hunter) : (0, 0);
            if (mob.MonsterType == MonsterType.Special
                || !hitSnapshot.Keys.Any(h => FightsForAPlayer(mapInstance.EcsWorld, h)) || random.RollsPercent(noDropChance))
            {
                return;
            }

            var drops = new KillLoot(lootOwner, doubleChance);
            foreach (var kind in lootInOrder)
            {
                await kind.DropAsync(kill, drops);
            }
        }
        finally
        {
            await ForgetHitsAsync(victim);
        }
    }

    // Rewards are given off the map, but only the victim's map may write its hit list.
    private static async Task ForgetHitsAsync(IAliveEntity victim)
    {
        if (victim.MapInstance is not { } map)
        {
            Forget();
            return;
        }

        try
        {
            await map.Executor.RunAsync(() =>
            {
                Forget();
                return Task.CompletedTask;
            });
        }
        catch (ObjectDisposedException)
        {
            // The map closed, taking its entities with it.
        }

        void Forget()
        {
            victim.HitList.Clear();
            victim.FirstHitCharacterId = null;
        }
    }

    // The first player to land a hit owns the loot; the top damage dealer stands in once they are gone.
    private PlayerComponentBundle? FindFirstHitter(IAliveEntity victim, long? firstHitCharacterId) =>
        sessionRegistry.Character(firstHitCharacterId) is { } player
            && victim.MapInstance is { } map && player.World == map.EcsWorld && player.World.IsAlive(player.Entity)
                ? player
                : null;

    private static PlayerComponentBundle? FindTopDamageDealer(MonsterKill kill)
    {
        PlayerComponentBundle? topDamageDealer = null;
        var topDamage = 0;
        foreach (var (handle, damage) in kill.Hits)
        {
            if (damage > topDamage && kill.TryFindPlayer(handle, out var player))
            {
                topDamage = damage;
                topDamageDealer = player;
            }
        }

        return topDamageDealer;
    }

    // A monster that only map NPCs fought leaves nothing behind.
    private static bool FightsForAPlayer(MapWorld world, Entity handle) =>
        world.IsAlive(handle)
        && (world.TryGetComponent<EntityIdentityComponent>(handle) is { VisualType: VisualType.Player }
            || world.TryGetComponent<MateStateComponent>(handle) != null);
}
