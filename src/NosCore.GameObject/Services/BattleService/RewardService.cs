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
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.EquipmentService;
using Microsoft.Extensions.Logging;
using NosCore.Algorithm.ExperienceShareService;
using NosCore.Algorithm.MonsterGoldService;
using NosCore.Algorithm.LevelPenaltyService;
using NosCore.Algorithm.LowLevelBoostService;
using NosCore.Algorithm.ReputationService;
using NosCore.Algorithm.SpExperienceService;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.GameObject.Messaging.Events;

namespace NosCore.GameObject.Services.BattleService;

// Reward distribution runs after a kill, exactly once. Monster XP is split among
// character attackers proportional to damage dealt. Gold and drops are rolled once per kill
// and spawned as map items owned by the first player to hit, or by whoever the group's looting
// mode hands them to.
public sealed class RewardService(
    IItemGenerationService itemGenerationService,
    IItemCatalog itemCatalog,
    IMapItemGenerationService mapItemGenerationService,
    INpcCombatCatalog catalog,
    IExperienceProgressionService experienceProgression,
    IExperienceBonusService experienceBonusService,
    IExperienceShareService experienceShareService,
    ILevelPenaltyService levelPenaltyService,
    IMonsterGoldService monsterGoldService,
    ILowLevelBoostService lowLevelBoostService,
    IGroupLootService groupLootService,
    IMateProgressionService mateProgression,
    IBuffService buffService,
    IEquipmentStatsService equipmentStatsService,
    ICardCatalog cardCatalog,
    SkillService.IPassiveSkillService passiveSkillService,
    IQuestDropService questDropService,
    IScriptedInstanceService scriptedInstanceService,
    IItemDeliveryService itemDeliveryService,
    IGameEventDispatcher gameEvents,
    IPenaltyService penaltyService,
    ISpExperienceService spExperienceService,
    IReputationService reputationService,
    IOptions<WorldConfiguration> worldConfiguration,
    ILogger<RewardService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, IRandomProvider random,
    ISessionRegistry sessionRegistry) : IRewardService
{
    // Flat fairy XP granted per qualifying kill.
    private const int FairyXpRate = 1;
    private const int NotFirstBlowExperienceDivisor = 3;

    public async Task DistributeAsync(IAliveEntity victim, IAliveEntity? killer, IReadOnlyDictionary<Entity, int> hitSnapshot,
        long? firstHitCharacterId = null)
    {
        try
        {
            // A summon fighting beside a player is worth nothing to whoever brings it down.
            if (victim is not INonPlayableEntity npc || victim.IsSummoned())
            {
                return;
            }

            var mob = npc.NpcMonster;
            if (mob == null)
            {
                return;
            }

            var mapInstance = victim.MapInstance;
            if (mapInstance == null)
            {
                return;
            }

            var totalDamage = hitSnapshot.Values.Sum();
            if (totalDamage <= 0)
            {
                return;
            }

            // Kills are rewarded in parallel; each one's experience goes in on the map, so two
            // kills credited to one player at once neither lose experience nor level up twice.
            await mapInstance.Executor.RunAsync(() => AwardExperienceAsync(victim, mob, totalDamage, hitSnapshot, firstHitCharacterId));
            var lootOwner = FindFirstHitter(victim, firstHitCharacterId) ?? FindTopDamageDealer(victim, hitSnapshot);
            var (doubleChance, noDropChance) = lootOwner is { } hunter ? DropChances(hunter) : (0, 0);
            var dropsLoot = mob.MonsterType != MonsterType.Special
                && hitSnapshot.Keys.Any(h => FightsForAPlayer(mapInstance.EcsWorld, h)) && !random.RollsPercent(noDropChance);
            if (dropsLoot && SharesLoot(victim, mob, mapInstance, hitSnapshot))
            {
                await GiveDropsToAttackersAsync(victim, mob, mapInstance, hitSnapshot);
            }
            else if (dropsLoot)
            {
                await SpawnDropsAsync(victim, mob, mapInstance, lootOwner, doubleChance);
            }

            await SpawnQuestDropsAsync(victim, mob, mapInstance, hitSnapshot);
            if (dropsLoot)
            {
                await SpawnGoldAsync(victim, mob, mapInstance, lootOwner, hitSnapshot);
            }
            _ = killer;
        }
        finally
        {
            victim.HitList.Clear();
            victim.FirstHitCharacterId = null;
        }
    }

    // A group splits the kill by its members' summed damage. Each member on the map receives
    // the group's part times their level's share of it, whether they hit the monster or not.
    private async Task AwardExperienceAsync(IAliveEntity victim, NpcMonsterDto mob, int totalDamage,
        IReadOnlyDictionary<Entity, int> hitSnapshot, long? firstHitCharacterId)
    {
        var parties = new Dictionary<long, (List<PlayerComponentBundle> Members, int Damage)>();
        foreach (var (handle, damage) in hitSnapshot)
        {
            if (!TryFindPlayer(victim, handle, out var player))
            {
                continue;
            }

            var key = PartyKey(player);
            if (parties.TryGetValue(key, out var party))
            {
                parties[key] = (party.Members, party.Damage + damage);
                continue;
            }

            parties[key] = (player.PartyOn(victim.MapInstance.EcsWorld), damage);
        }

        foreach (var (members, damage) in parties.Values.Where(p => p.Members.Count > 0))
        {
            var share = damage / (double)totalDamage;
            var levelSum = members.Sum(m => m.Level);
            // The first hitter may have left the map since, but their party still counts as first.
            var landedFirst = firstHitCharacterId is not { } first
                || members.Any(m => m.CharacterId == first || m.Group.IsMember(first));
            foreach (var member in members)
            {
                await AwardMemberExperienceAsync(member, mob,
                    share * experienceShareService.GetExperienceShare(member.Level, levelSum), landedFirst);
            }
        }
    }

    private static long PartyKey(PlayerComponentBundle player) =>
        player.Group.Count > 1 ? player.Group.GroupId : -player.CharacterId - 1;

    private async Task AwardMemberExperienceAsync(PlayerComponentBundle player, NpcMonsterDto mob, double share,
        bool landedFirst)
    {
        var bonus = experienceBonusService.GetBonus(player);
        var rate = player.MapInstance?.XpRate ?? 1;
        var levelGapPenalty = levelPenaltyService.GetExperiencePenalty(player.Level, mob.Level);
        var baseLevelXp = (long)(mob.Xp * share * levelGapPenalty
            * lowLevelBoostService.GetExperienceBoost(player.Level) * rate);
        if (!landedFirst)
        {
            baseLevelXp /= NotFirstBlowExperienceDivisor;
            await player.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotFirstAttaquantExperienceReduced));
        }

        var levelXp = bonus.ApplyToExperience(baseLevelXp);
        // A hero-level character's job experience kept its full value against monsters 12 to 22 levels
        // below it in a trace, while every character without one lost the same share as its level
        // experience; that single character is all that backs the exemption.
        var jobLevelGapPenalty = player.HeroLevel > 0 ? 1 : levelGapPenalty;
        var jobXp = bonus.ApplyToJobExperience((long)(mob.JobXp * share * jobLevelGapPenalty
            * lowLevelBoostService.GetJobExperienceBoost(player.Level) * rate));
        var heroXp = bonus.ApplyToHeroExperience((long)(mob.HeroXp * share));

        var spXp = 0L;
        if (player.UseSp)
        {
            var spInstance = player.InventoryService
                .LoadBySlotAndType(EquipmentType.Sp, NoscorePocketType.Wear)
                ?.ItemInstance as SpecialistInstance;
            if (spInstance != null)
            {
                spXp = (long)(mob.JobXp * share * spExperienceService.GetKillMultiplier(spInstance.SpLevel));
                jobXp /= spExperienceService.GetJobExperienceDivisor(spInstance.SpLevel);
            }
        }

        // Fairy XP is a flat per-kill grant gated on the mob being within ±15 levels
        // of the player. Out-of-bracket kills grant nothing,
        // so early-game farming doesn't power-level fairies on low-level mobs.
        var fairyXp = 0;
        if (Math.Abs(player.Level - mob.Level) <= 15)
        {
            fairyXp = bonus.ApplyToFairyExperience(FairyXpRate);
        }

        if (!bonus.NoExperience && !await penaltyService.IsRunningAsync(player.AccountId, PenaltyType.BlockExp))
        {
            await experienceProgression.AddExperienceAsync(player, levelXp, jobXp, heroXp, spXp, fairyXp);
            await mateProgression.AddExperienceAsync(player, levelXp);
        }
        await mateProgression.AddAgilityAsync(player, mob.Level);

        await AwardReputationAsync(player, mob, bonus);
        await AwardDignityAsync(player, mob);
    }

    // A drop's chance is in parts per DropChanceScale, scaled by the map's drop rate.
    public const int DropChanceScale = 100000;

    private bool DropRolls(DropDto drop, Services.MapInstanceGenerationService.MapInstance mapInstance) =>
        random.Next(0, DropChanceScale) < drop.DropChance * mapInstance.DropRate;

    private const int MaxItemDropsPerKill = 4;

    private List<DropDto> RolledDrops(NpcMonsterDto mob, Services.MapInstanceGenerationService.MapInstance mapInstance) =>
        catalog.GetDrops(mob.NpcMonsterVNum)
            .Concat(catalog.GetMapDrops(mapInstance.Map.MapId))
            .OrderBy(_ => random.Next(0, int.MaxValue))
            .Where(drop => DropRolls(drop, mapInstance))
            .Take(MaxItemDropsPerKill)
            .ToList();

    // In Glacernon and on elite monsters nothing falls to the ground: loot goes into every attacker's bag.
    // A kill only mates fought has no bag to fill, so its loot falls as usual.
    private static bool SharesLoot(IAliveEntity victim, NpcMonsterDto mob, Services.MapInstanceGenerationService.MapInstance mapInstance,
        IReadOnlyDictionary<Entity, int> hitSnapshot) =>
        (mapInstance.IsAct4 || mob.MonsterType == MonsterType.Elite) && Attackers(victim, hitSnapshot).Count > 0;

    private (int Double, int None) DropChances(PlayerComponentBundle player)
    {
        int doubleChance = 0, noDropChance = 0;
        var cards = buffService.GetActiveBuffs(player).SelectMany(b => b.BCards)
            .Concat(equipmentStatsService.Resolve(player).BCards ?? [])
            .Concat(player.MedalBCards(itemCatalog, cardCatalog))
            .Concat(passiveSkillService.GetBCards(player));
        foreach (var bCard in cards)
        {
            switch (bCard.Effect())
            {
                case BCardEffect.DropX2Chance:
                    doubleChance += BattleStatsProvider.ScaleByLevel(bCard, player.Level);
                    break;
                case BCardEffect.NoDropChance:
                    noDropChance += BattleStatsProvider.ScaleByLevel(bCard, player.Level);
                    break;
            }
        }

        return (doubleChance, noDropChance);
    }

    public long GoldBonus(PlayerComponentBundle player, long amount) =>
        (long)(amount * (1 + GoldBonusPercent(player) / 100d)) - amount;

    private int GoldBonusPercent(PlayerComponentBundle player)
    {
        var percent = 0;
        var cards = buffService.GetActiveBuffs(player).SelectMany(b => b.BCards)
            .Concat(equipmentStatsService.Resolve(player).BCards ?? [])
            .Concat(player.MedalBCards(itemCatalog, cardCatalog))
            .Concat(passiveSkillService.GetBCards(player));
        foreach (var bCard in cards)
        {
            switch (bCard.Effect())
            {
                case BCardEffect.ItemIncreaseEarnedGold:
                    percent += BattleStatsProvider.ScaleByLevel(bCard, player.Level);
                    break;
                case BCardEffect.ItemIncreaseEarnedGoldNegated:
                    percent -= BattleStatsProvider.ScaleByLevel(bCard, player.Level);
                    break;
            }
        }

        return percent;
    }

    private async Task AwardReputationAsync(PlayerComponentBundle player, NpcMonsterDto mob, ExperienceBonus bonus)
    {
        var reputation = reputationService.GetMonsterKillReputation(mob.Level);
        if (player.MapInstance.MapInstanceType != MapInstanceType.BaseMapInstance || reputation == 0
            || !await player.MayGainReputationAsync(penaltyService))
        {
            return;
        }
        player.Reputation += bonus.ApplyToReputation(reputation);
        await player.SendPacketAsync(player.GenerateFd());
    }

    // A kill earns half a point of dignity, so every second one moves the bar. Players nearby are
    // sent the new look, since the dignity icon can change tier. Which chat line, if any, tells the
    // player is not known yet (#4979), so none is sent.
    private static async Task AwardDignityAsync(PlayerComponentBundle player, NpcMonsterDto mob)
    {
        if (player.Level <= 20 || player.Level >= mob.Level || player.Dignity >= 100)
        {
            return;
        }
        player.DignityHalfPoint = !player.DignityHalfPoint;
        if (player.DignityHalfPoint)
        {
            return;
        }
        player.Dignity = (short)(player.Dignity + 1);
        await player.SendPacketAsync(player.GenerateFd());
        if (player.MapInstance != null)
        {
            await player.MapInstance.SendPacketAsync(player.GenerateIn(string.Empty));
        }
    }

    // The first player to land a hit owns the loot; the top damage dealer stands in once they are gone.
    private PlayerComponentBundle? FindFirstHitter(IAliveEntity victim, long? firstHitCharacterId) =>
        sessionRegistry.Character(firstHitCharacterId) is { } player
            && victim.MapInstance is { } map && player.World == map.EcsWorld && player.World.IsAlive(player.Entity)
                ? player
                : null;

    private static PlayerComponentBundle? FindTopDamageDealer(IAliveEntity victim, IReadOnlyDictionary<Entity, int> hitSnapshot)
    {
        PlayerComponentBundle? topDamageDealer = null;
        var topDamage = 0;
        foreach (var (handle, damage) in hitSnapshot)
        {
            if (damage > topDamage && TryFindPlayer(victim, handle, out var player))
            {
                topDamage = damage;
                topDamageDealer = player;
            }
        }

        return topDamageDealer;
    }

    private long? NextOwner(IAliveEntity victim, PlayerComponentBundle? lootOwner) =>
        lootOwner is { } dealer ? groupLootService.AssignOwner(dealer, victim) : null;

    private async Task SpawnDropsAsync(IAliveEntity victim, NpcMonsterDto mob, Services.MapInstanceGenerationService.MapInstance mapInstance, PlayerComponentBundle? lootOwner, int doubleChance)
    {
        foreach (var drop in RolledDrops(mob, mapInstance))
        {

            try
            {
                var item = itemGenerationService.Create(drop.VNum, (short)drop.Amount);
                // Anyone may pick up what falls in the Land of Death.
                var owner = mapInstance.MapInstanceType == MapInstanceType.LodInstance ? null : NextOwner(victim, lootOwner);
                var dropped = mapItemGenerationService.Create(mapInstance, item, victim.PositionX, victim.PositionY, owner);
                if (owner != null && lootOwner is { } hunter)
                {
                    await groupLootService.AnnounceDropAsync(hunter, victim, drop.VNum);
                }

                await mapInstance.SendPacketAsync(dropped.GenerateDrop());

                // Only a drop assigned to the hunter, not one shared out to the group, can come twice.
                if (owner is { } ownerId && ownerId == lootOwner?.CharacterId && random.RollsPercent(doubleChance))
                {
                    var again = mapItemGenerationService.Create(mapInstance,
                        itemGenerationService.Create(drop.VNum, (short)drop.Amount), victim.PositionX, victim.PositionY, owner);
                    if (lootOwner is { } twiceHunter)
                    {
                        await groupLootService.AnnounceDropAsync(twiceHunter, victim, drop.VNum);
                    }

                    await mapInstance.SendPacketAsync(again.GenerateDrop());
                }
            }
            catch (System.Exception ex)
            {
                logger.LogWarning(ex, logLanguage[LogLanguageKey.DROP_SPAWN_FAILED], drop.VNum, mob.NpcMonsterVNum);
            }
        }
    }

    // A quest item drops for each attacker still collecting it, and for each member of their party on the
    // map, and only the one it fell for may pick it up.
    private async Task SpawnQuestDropsAsync(IAliveEntity victim, NpcMonsterDto mob, Services.MapInstanceGenerationService.MapInstance mapInstance, IReadOnlyDictionary<Entity, int> hitSnapshot)
    {
        var timeSpaceId = scriptedInstanceService.GetRun(mapInstance.MapInstanceId) is { Host: TimeSpaceRunHost host }
            ? host.Entrance.Definition?.Id
            : null;
        var collectors = Attackers(victim, hitSnapshot)
            .SelectMany(attacker => attacker.PartyOn(mapInstance.EcsWorld).Prepend(attacker))
            .DistinctBy(player => player.CharacterId)
            .ToList();
        foreach (var (vNum, collector) in questDropService.RollDrops(collectors, mob, mapInstance.DropRate, timeSpaceId))
        {
            try
            {
                var dropped = mapItemGenerationService.Create(mapInstance, itemGenerationService.Create(vNum, 1),
                    victim.PositionX, victim.PositionY, collector.CharacterId);
                await mapInstance.SendPacketAsync(dropped.GenerateDrop());
            }
            catch (System.Exception ex)
            {
                logger.LogWarning(ex, logLanguage[LogLanguageKey.DROP_SPAWN_FAILED], vNum, mob.NpcMonsterVNum);
            }
        }
    }

    // A monster that only map NPCs fought leaves nothing behind.
    private static bool FightsForAPlayer(MapWorld world, Entity handle) =>
        world.IsAlive(handle)
        && (world.TryGetComponent<Ecs.Components.EntityIdentityComponent>(handle) is { VisualType: Shared.Enumerations.VisualType.Player }
            || world.TryGetComponent<Ecs.Components.MateStateComponent>(handle) != null);

    private static List<PlayerComponentBundle> Attackers(IAliveEntity victim, IReadOnlyDictionary<Entity, int> hitSnapshot)
    {
        var attackers = new List<PlayerComponentBundle>();
        foreach (var handle in hitSnapshot.Keys)
        {
            if (TryFindPlayer(victim, handle, out var player))
            {
                attackers.Add(player);
            }
        }

        return attackers;
    }

    private async Task GiveDropsToAttackersAsync(IAliveEntity victim, NpcMonsterDto mob, Services.MapInstanceGenerationService.MapInstance mapInstance, IReadOnlyDictionary<Entity, int> hitSnapshot)
    {
        var attackers = Attackers(victim, hitSnapshot);
        foreach (var drop in RolledDrops(mob, mapInstance))
        {
            foreach (var attacker in attackers)
            {
                try
                {
                    await itemDeliveryService.DeliverAsync(attacker, itemGenerationService.Create(drop.VNum, (short)drop.Amount));
                    await gameEvents.RaiseAsync(new ItemsReceivedEvent(attacker, drop.VNum, (short)drop.Amount));
                }
                catch (System.Exception ex)
                {
                    logger.LogWarning(ex, logLanguage[LogLanguageKey.DROP_SPAWN_FAILED], drop.VNum, mob.NpcMonsterVNum);
                }
            }
        }
    }

    private async Task GiveGoldAsync(PlayerComponentBundle player, ItemDto gold, long amount)
    {
        var maxGold = worldConfiguration.Value.MaxGoldAmount;
        var bonus = GoldBonus(player, amount);
        if (player.Gold + amount + bonus > maxGold)
        {
            player.Gold = maxGold;
            await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.MaxGoldReached));
        }
        else
        {
            player.Gold += amount + bonus;
            await player.SendPacketAsync(player.GenerateGoldReceived(amount, gold.Name[player.AccountLanguage], bonus));
        }

        await player.SendPacketAsync(player.GenerateGold());
    }

    private async Task SpawnGoldAsync(IAliveEntity victim, NpcMonsterDto mob, Services.MapInstanceGenerationService.MapInstance mapInstance, PlayerComponentBundle? lootOwner, IReadOnlyDictionary<Entity, int> hitSnapshot)
    {
        if (mapInstance.MapInstanceType != MapInstanceType.BaseMapInstance
            && mapInstance.MapInstanceType != MapInstanceType.TimeSpaceInstance)
        {
            return;
        }

        var (minGold, maxGold) = monsterGoldService.GetGoldDrop(mob.Level);
        var goldAmount = random.Next(minGold, maxGold + 1) * catalog.GetGoldMultiplier(mapInstance.Map.MapId);
        if (lootOwner is { } owner
            && random.Next(0, 100) >= levelPenaltyService.GetGoldPenalty(owner.Level, mob.Level) * 100)
        {
            return;
        }

        if (goldAmount <= 0 || itemCatalog.GetItemWithEffect(ItemEffectType.Gold) is not { } gold) return;

        if (SharesLoot(victim, mob, mapInstance, hitSnapshot))
        {
            foreach (var attacker in Attackers(victim, hitSnapshot))
            {
                await GiveGoldAsync(attacker, gold, goldAmount);
            }

            return;
        }

        try
        {
            var goldItem = itemGenerationService.Create(gold.VNum, (short)System.Math.Min(goldAmount, short.MaxValue));
            var dropped = mapItemGenerationService.Create(mapInstance, goldItem, victim.PositionX, victim.PositionY,
                NextOwner(victim, lootOwner));
            await mapInstance.SendPacketAsync(dropped.GenerateDrop());
        }
        catch (System.Exception ex)
        {
            logger.LogWarning(ex, logLanguage[LogLanguageKey.GOLD_DROP_SPAWN_FAILED], mob.NpcMonsterVNum);
        }
    }

    // HitList uses Arch Entity handles, so we walk the same world back to the owning
    // player bundle. AddExperienceAsync is an extension on PlayerComponentBundle (not
    // PlayerComponentBundle) because it dispatches through strongly-typed bundle getters/setters
    // for level / LevelXp / JobLevelXp / HeroLevelXp.
    private static bool TryFindPlayer(IAliveEntity victim, Entity handle, out PlayerComponentBundle player)
    {
        if (victim.MapInstance is not null)
        {
            var world = victim.MapInstance.EcsWorld;
            if (world.IsAlive(handle))
            {
                var identity = world.TryGetComponent<Ecs.Components.EntityIdentityComponent>(handle);
                if (identity is { VisualType: Shared.Enumerations.VisualType.Player })
                {
                    player = new PlayerComponentBundle(handle, world);
                    return true;
                }
            }
        }
        player = default;
        return false;
    }
}
