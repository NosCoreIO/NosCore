//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NosCore.Algorithm.DropRarityService;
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
using NosCore.Networking;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.BattleService.KillRewards;

public sealed class ItemKillLoot(
    INpcCombatCatalog catalog,
    IItemCatalog itemCatalog,
    IItemGenerationService itemGenerationService,
    IDropRarityService dropRarity,
    IMapItemGenerationService mapItemGenerationService,
    IGroupLootService groupLootService,
    IItemDeliveryService itemDeliveryService,
    IGameEventDispatcher gameEvents,
    IRandomProvider random,
    ILogger<ItemKillLoot> logger,
    ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IKillLoot
{
    // A drop's chance is in parts per DropChanceScale, scaled by the map's drop rate.
    public const int DropChanceScale = 100000;

    private const int MaxItemDropsPerKill = 4;

    public int Order => 100;

    public Task DropAsync(MonsterKill kill, KillLoot loot) =>
        kill.SharesLoot() ? GiveToAttackersAsync(kill) : SpawnAsync(kill, loot);

    private bool DropRolls(DropDto drop, MapInstance mapInstance) =>
        random.Next(0, DropChanceScale) < drop.DropChance * mapInstance.DropRate;

    private List<DropDto> RolledDrops(NpcMonsterDto mob, MapInstance mapInstance) =>
        catalog.GetDrops(mob.NpcMonsterVNum)
            .Concat(catalog.GetMapDrops(mapInstance.Map.MapId))
            .OrderBy(_ => random.Next(0, int.MaxValue))
            .Where(drop => DropRolls(drop, mapInstance))
            .Take(MaxItemDropsPerKill)
            .ToList();

    // Only weapons and armour roll a rarity when they drop; whether other wearables do is unknown (#4893).
    private IItemInstance CreateDrop(short vnum, short amount) =>
        itemCatalog.GetItem(vnum) is { ItemType: ItemType.Weapon or ItemType.Armor }
            ? itemGenerationService.Create(vnum, amount, dropRarity.GetRarity(random.NextDouble() * dropRarity.RollRange))
            : itemGenerationService.Create(vnum, amount);

    private async Task SpawnAsync(MonsterKill kill, KillLoot loot)
    {
        var (victim, mob, mapInstance) = (kill.Victim, kill.Mob, kill.Map);
        var lootOwner = loot.Owner;
        foreach (var drop in RolledDrops(mob, mapInstance))
        {
            try
            {
                var item = CreateDrop(drop.VNum, (short)drop.Amount);
                var owner = mapInstance.Kind.ReservesDrops ? NextOwner(kill, loot) : null;
                var dropped = mapItemGenerationService.Create(mapInstance, item, victim.PositionX, victim.PositionY, owner);
                if (owner != null && lootOwner is { } hunter)
                {
                    await groupLootService.AnnounceDropAsync(hunter, victim, drop.VNum);
                }

                await mapInstance.SendPacketAsync(dropped.GenerateDrop());

                // Only a drop assigned to the hunter, not one shared out to the group, can come twice.
                if (owner is { } ownerId && ownerId == lootOwner?.CharacterId && random.RollsPercent(loot.DoubleChance))
                {
                    var again = mapItemGenerationService.Create(mapInstance,
                        CreateDrop(drop.VNum, (short)drop.Amount), victim.PositionX, victim.PositionY, owner);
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

    private long? NextOwner(MonsterKill kill, KillLoot loot) =>
        loot.Owner is { } dealer ? groupLootService.AssignOwner(dealer, kill.Victim) : null;

    private async Task GiveToAttackersAsync(MonsterKill kill)
    {
        var attackers = kill.Attackers();
        foreach (var drop in RolledDrops(kill.Mob, kill.Map))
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
                    logger.LogWarning(ex, logLanguage[LogLanguageKey.DROP_SPAWN_FAILED], drop.VNum, kill.Mob.NpcMonsterVNum);
                }
            }
        }
    }
}
