//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NosCore.Algorithm.DropRarityService;
using NosCore.Algorithm.ItemDropPenaltyService;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Networking;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.BattleService.KillRewards;

public sealed class ItemKillLoot(
    INpcCombatCatalog catalog,
    IItemCatalog itemCatalog,
    IItemGenerationService itemGenerationService,
    IDropRarityService dropRarity,
    IItemDropPenaltyService itemDropPenalty,
    IMapItemGenerationService mapItemGenerationService,
    IGroupLootService groupLootService,
    IItemDeliveryService itemDeliveryService,
    IGameEventDispatcher gameEvents,
    IQuestDropService questDropService,
    IRandomProvider random,
    ILogger<ItemKillLoot> logger,
    ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IKillLoot
{
    // A drop's chance is in parts per DropChanceScale, scaled by the map's drop rate.
    public const int DropChanceScale = 100000;

    private const int MaxItemDropsPerKill = 4;

    public int Order => 100;

    public Task DropAsync(MonsterKill kill, KillLoot loot)
    {
        if (!kill.Map.Kind.DropsItems)
        {
            return Task.CompletedTask;
        }

        return kill.SharesLoot() ? GiveToAttackersAsync(kill, loot) : SpawnAsync(kill, loot);
    }

    private bool DropRolls(DropDto drop, MapInstance mapInstance, double share) =>
        random.Next(0, DropChanceScale) < drop.DropChance * mapInstance.DropRate * share;

    private List<DropDto> RolledDrops(MonsterKill kill, KillLoot loot)
    {
        var (monsterShare, mapShare) = loot.Owner is { } owner
            ? (itemDropPenalty.GetMonsterDropPenalty(owner.Level, kill.Mob.Level), itemDropPenalty.GetMapDropPenalty(owner.Level, kill.Mob.Level))
            : (1, 1);
        var collectors = kill.Map.EcsWorld.PartiesOf(kill.Hits.Keys);
        return catalog.GetDrops(kill.Mob.NpcMonsterVNum)
            .Where(drop => !questDropService.ReplacesLoot(collectors, kill.Mob, drop.VNum))
            .Concat(catalog.GetMapDrops(kill.Map.Map.MapId))
            .OrderBy(_ => random.Next(0, int.MaxValue))
            .Where(drop => DropRolls(drop, kill.Map, drop.MonsterVNum is null ? mapShare : monsterShare))
            .Take(MaxItemDropsPerKill)
            .ToList();
    }

    // Only weapons and armour roll a rarity when they drop; whether other wearables do is unknown (#4893).
    private IItemInstance CreateDrop(short vnum, short amount) =>
        itemCatalog.GetItem(vnum) is { ItemType: ItemType.Weapon or ItemType.Armor }
            ? itemGenerationService.Create(vnum, amount, dropRarity.GetRarity(random.NextDouble() * dropRarity.RollRange))
            : itemGenerationService.Create(vnum, amount);

    private async Task SpawnAsync(MonsterKill kill, KillLoot loot)
    {
        var (victim, mob, mapInstance) = (kill.Victim, kill.Mob, kill.Map);
        var lootOwner = loot.Owner;
        foreach (var drop in RolledDrops(kill, loot))
        {
            try
            {
                var owner = mapInstance.Kind.ReservesDrops ? NextOwner(kill, loot) : null;
                await PlaceAsync(kill, loot, drop, owner);

                // Only a drop assigned to the hunter, not one shared out to the group, can come twice.
                if (owner is { } ownerId && ownerId == lootOwner?.CharacterId && random.RollsPercent(loot.DoubleChance))
                {
                    await PlaceAsync(kill, loot, drop, owner);
                }
            }
            catch (System.Exception ex)
            {
                logger.LogWarning(ex, logLanguage[LogLanguageKey.DROP_SPAWN_FAILED], drop.VNum, mob.NpcMonsterVNum);
            }
        }
    }

    private async Task PlaceAsync(MonsterKill kill, KillLoot loot, DropDto drop, long? owner)
    {
        var hunter = owner == null ? null : loot.Owner;
        var dropped = mapItemGenerationService.Create(kill.Map, CreateDrop(drop.VNum, (short)drop.Amount),
            kill.Victim.PositionX, kill.Victim.PositionY, owner, hunter is { } partyHunter && groupLootService.LootsAsParty(partyHunter));
        if (hunter is { } announcer)
        {
            await groupLootService.AnnounceDropAsync(announcer, drop.VNum);
        }

        await kill.Map.SendPacketAsync(dropped.GenerateDrop());
    }

    private long? NextOwner(MonsterKill kill, KillLoot loot) =>
        loot.Owner is { } dealer ? groupLootService.AssignOwner(dealer, kill.Victim) : null;

    private async Task GiveToAttackersAsync(MonsterKill kill, KillLoot loot)
    {
        var attackers = kill.Attackers();
        foreach (var drop in RolledDrops(kill, loot))
        {
            await attackers.ForEachPlayerAsync(async attacker =>
            {
                try
                {
                    // Hunting has no end, so unlike a prize a drop does not go to a parcel box that is full.
                    var item = CreateDrop(drop.VNum, (short)drop.Amount);
                    if (!await itemDeliveryService.HasRoomForAsync(attacker, [item]))
                    {
                        return;
                    }

                    await itemDeliveryService.GiveAsync(attacker, item);
                    await gameEvents.RaiseAsync(new ItemsReceivedEvent(attacker, drop.VNum, (short)drop.Amount));
                }
                catch (System.Exception ex)
                {
                    logger.LogWarning(ex, logLanguage[LogLanguageKey.DROP_SPAWN_FAILED], drop.VNum, kill.Mob.NpcMonsterVNum);
                }
            });
        }
    }
}
