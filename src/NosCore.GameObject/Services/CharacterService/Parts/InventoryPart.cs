//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService.Parts;

public class InventoryPart(IDao<IItemInstanceDto?, Guid> itemInstanceDao,
        IDao<InventoryItemInstanceDto, Guid> inventoryItemInstanceDao, IItemGenerationService itemProvider,
        IShellOptionService shellOptionService,
        ILogger<InventoryPart> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    : ICharacterPart
{
    // Max HP/MP depend on what is worn.
    public int Order => -100;

    public async Task LoadAsync(PlayerComponentBundle player)
    {
        var characterId = player.CharacterId;
        var inventories = await inventoryItemInstanceDao.Where(s => s.CharacterId == characterId).ToListAsync();
        var ids = inventories.Select(o => o.ItemInstanceId).ToList();
        var itemInstances = (await itemInstanceDao.Where(s => ids.Contains(s.Id)).ToListAsync()).OfType<IItemInstanceDto>()
            .ToDictionary(s => s.Id);
        var inventory = player.Inventory;
        inventories.ForEach(k => inventory[k.ItemInstanceId] =
            InventoryItemInstance.Create(itemProvider.Convert(itemInstances[k.ItemInstanceId]),
                characterId, k));
        foreach (var (pocket, slot) in inventory.SharedSlots())
        {
            logger.LogError(logLanguage[LogLanguageKey.INVENTORY_SLOT_HOLDS_SEVERAL_ITEMS], slot, pocket);
        }

        await shellOptionService.AttachAsync(inventory.Values.Select(i => i.ItemInstance));
    }

    public Task SaveAsync(PlayerComponentBundle player) => SaveBagAsync(player);

    internal async Task<ItemPayment?> SaveBagAsync(PlayerComponentBundle player)
    {
        var characterId = player.CharacterId;
        // The last payment and the items must come from the same copy of the bag.
        var held = player.Inventory.Snapshot(out var payment);

        var storedItems = await inventoryItemInstanceDao.Where(i => i.CharacterId == characterId).ToListAsync();
        var heldPlaces = held.ToDictionary(i => i.Id, i => (i.Slot, i.Type));
        var itemsToDelete = storedItems.Where(i => !heldPlaces.ContainsKey(i.Id)).ToList();
        // Rows that changed place are written again from scratch: updating them in place
        // breaks the unique (CharacterId, Slot, Type) index as soon as two of them swap.
        var movedItems = storedItems
            .Where(i => heldPlaces.TryGetValue(i.Id, out var place) && place != (i.Slot, i.Type))
            .Select(i => i.Id).ToArray();

        // Child rows go first, then their ItemInstance rows.
        await inventoryItemInstanceDao.TryDeleteAsync(itemsToDelete.Select(s => s.Id).Concat(movedItems).ToArray())
            .OrFailAsync("InventoryItemInstance delete");
        var instancesToDelete = itemsToDelete.Select(s => s.ItemInstanceId).ToHashSet();
        var deletedRows = itemsToDelete.Select(s => s.Id).ToHashSet();
        var stillHeld = (await inventoryItemInstanceDao.Where(i => instancesToDelete.Contains(i.ItemInstanceId)).ToListAsync())
            .Where(i => !deletedRows.Contains(i.Id))
            .Select(i => i.ItemInstanceId)
            .Concat(held.Select(i => i.ItemInstanceId))
            .Where(instancesToDelete.Contains)
            .ToHashSet();
        foreach (var shared in stillHeld)
        {
            logger.LogError(logLanguage[LogLanguageKey.ITEM_INSTANCE_STILL_HELD], shared, characterId);
        }

        await itemInstanceDao.TryDeleteAsync(instancesToDelete.Except(stillHeld).ToArray())
            .OrFailAsync("ItemInstance delete");

        // ItemInstance rows go in first so the FK on InventoryItemInstance.ItemInstanceId resolves.
        await itemInstanceDao.TryInsertOrUpdateAsync(held.Select(s => s.ItemInstance).ToArray())
            .OrFailAsync("ItemInstance upsert");
        await shellOptionService.StoreChangedAsync(held.Select(s => s.ItemInstance));
        await inventoryItemInstanceDao.TryInsertOrUpdateAsync(held.ToArray())
            .OrFailAsync("InventoryItemInstance upsert");
        return payment;
    }
}
