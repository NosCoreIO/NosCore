//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Dto;
using System.Linq;
using System.Collections.Generic;
using System;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Services.FairyBeadService;

public sealed class FairyBeadService(IInventoryService inventoryService, IItemGenerationService itemProvider) : IFairyBeadService
{
    public bool IsFairyBead(IItemInstance? item) =>
        item is BoxInstance { Item: { Effect: ItemEffectType.Holder } bead }
        && (HolderEffectValue)bead.EffectValue == HolderEffectValue.Fairy;

    public FairyStored? Store(PlayerComponentBundle character, short beadSlot, NoscorePocketType fairyPocket, short fairySlot)
    {
        if (fairyPocket != NoscorePocketType.Equipment)
        {
            return null;
        }

        var inventory = character.Inventory;
        var beadItem = inventory.LoadBySlotAndType(beadSlot, NoscorePocketType.Equipment);
        var fairyItem = inventory.LoadBySlotAndType(fairySlot, fairyPocket);
        if (beadItem?.ItemInstance is not BoxInstance { HoldingVNum: null or 0 } bead
            || !IsFairyBead(bead)
            || fairyItem?.ItemInstance is not WearableInstance { Item.EquipmentSlot: EquipmentType.Fairy } fairy)
        {
            return null;
        }

        bead.HoldingVNum = fairy.ItemVNum;
        // A Steam Drone falls back to its first level in a bead.
        bead.ElementRate = fairy.IsSteamDrone ? null : fairy.ElementRate;
        bead.BoundCharacterId = fairy.BoundCharacterId;
        bead.ItemDeleteTime = fairy.ItemDeleteTime;
        bead.Upgrade = fairy.Upgrade;
        bead.IsOvercharged = fairy.IsOvercharged;
        bead.IsRestored = fairy.IsRestored;
        CopyOptions(fairy, bead);
        var remaining = inventoryService.RemoveItemAmountFromInventory(character, 1, fairyItem.ItemInstanceId);
        return new FairyStored(fairyItem, remaining, beadItem);
    }

    public WearableInstance TakeOut(BoxInstance bead)
    {
        var fairy = (WearableInstance)itemProvider.Create(bead.HoldingVNum ?? throw new InvalidOperationException("The bead is empty."), 1);
        fairy.ElementRate = bead.ElementRate;
        fairy.BoundCharacterId = bead.BoundCharacterId;
        fairy.ItemDeleteTime = bead.ItemDeleteTime;
        fairy.Upgrade = bead.Upgrade;
        fairy.IsOvercharged = bead.IsOvercharged;
        fairy.IsRestored = bead.IsRestored;
        CopyOptions(bead, fairy);
        return fairy;
    }

    private static void CopyOptions(IItemWithOptions from, IItemWithOptions to) =>
        to.ChangeOptions((from.EquipmentOptions ?? []).Select(o => o.CopyFor(to.Id)));
}
