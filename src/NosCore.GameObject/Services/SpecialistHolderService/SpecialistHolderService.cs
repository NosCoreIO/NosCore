//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Services.SpecialistHolderService;

public sealed class SpecialistHolderService(IInventoryService inventoryService, IItemGenerationService itemProvider) : ISpecialistHolderService
{
    private const byte PartnerSpecialistHolderSubType = 6;

    public bool IsSpecialistHolder(IItemInstance? item) =>
        item is BoxInstance { Item: { Effect: ItemEffectType.Holder } holder }
        && (HolderEffectValue)holder.EffectValue is HolderEffectValue.SpecialistCard or HolderEffectValue.GoldenSpecialistCard;

    public bool IsPartnerSpecialistHolder(IItemInstance? item) =>
        item is BoxInstance { Item: { ItemType: ItemType.Box, ItemSubType: PartnerSpecialistHolderSubType } holder }
        && (BoxItemEffectType)holder.Effect == BoxItemEffectType.NosMateHolder;

    public bool CanStore(SpecialistInstance card) => card.Rare != SpUpgradeOperationBase.DestroyedSoulRare;

    public void Store(SpecialistInstance card, BoxInstance holder)
    {
        holder.HoldingVNum = card.ItemVNum;
        holder.Upgrade = card.Upgrade;
        holder.Design = card.Design;
        holder.BoundCharacterId = card.BoundCharacterId;
        holder.Xp = card.Xp;
        holder.SpLevel = card.SpLevel;
        holder.SpStoneUpgrade = card.SpStoneUpgrade;
        holder.SpDamage = card.SpDamage;
        holder.SpDefence = card.SpDefence;
        holder.SpElement = card.SpElement;
        holder.SpHp = card.SpHp;
        holder.SpFire = card.SpFire;
        holder.SpWater = card.SpWater;
        holder.SpLight = card.SpLight;
        holder.SpDark = card.SpDark;
        holder.SlDamage = card.SlDamage;
        holder.SlDefence = card.SlDefence;
        holder.SlElement = card.SlElement;
        holder.SlHp = card.SlHp;
        holder.Agility = card.Agility;
        holder.FirstPartnerSkillRank = card.FirstPartnerSkillRank;
        holder.SecondPartnerSkillRank = card.SecondPartnerSkillRank;
        holder.ThirdPartnerSkillRank = card.ThirdPartnerSkillRank;
    }

    public SpecialistStoreResult StoreFromEquipment(PlayerComponentBundle character, short cardSlot, short holderSlot)
    {
        if (character.InExchangeOrShop)
        {
            return SpecialistStoreOutcome.Ignored;
        }

        var cardItem = character.Inventory.LoadBySlotAndType(cardSlot, NoscorePocketType.Equipment);
        var holderItem = character.Inventory.LoadBySlotAndType(holderSlot, NoscorePocketType.Equipment);
        if (cardItem?.ItemInstance is not SpecialistInstance card
            || holderItem == null
            || !IsSpecialistHolder(holderItem.ItemInstance)
            || holderItem.ItemInstance is not BoxInstance { HoldingVNum: null or 0 } holder)
        {
            return SpecialistStoreOutcome.Ignored;
        }

        if (!CanStore(card))
        {
            return SpecialistStoreOutcome.CannotStore;
        }

        Store(card, holder);
        var remaining = inventoryService.RemoveItemAmountFromInventory(character, 1, cardItem.ItemInstanceId);
        return new SpecialistStored(cardItem, remaining, holderItem);
    }

    public SpecialistInstance TakeOut(BoxInstance holder)
    {
        var card = (SpecialistInstance)itemProvider.Create(holder.HoldingVNum ?? throw new InvalidOperationException("The holder is empty."), 1, 0, holder.Upgrade, (byte)holder.Design);
        card.BoundCharacterId = holder.BoundCharacterId;
        card.Xp = holder.Xp;
        card.SpLevel = holder.SpLevel;
        card.SpStoneUpgrade = holder.SpStoneUpgrade;
        card.SpDamage = holder.SpDamage;
        card.SpDefence = holder.SpDefence;
        card.SpElement = holder.SpElement;
        card.SpHp = holder.SpHp;
        card.SpFire = holder.SpFire;
        card.SpWater = holder.SpWater;
        card.SpLight = holder.SpLight;
        card.SpDark = holder.SpDark;
        card.SlDamage = holder.SlDamage;
        card.SlDefence = holder.SlDefence;
        card.SlElement = holder.SlElement;
        card.SlHp = holder.SlHp;
        card.Agility = holder.Agility;
        card.FirstPartnerSkillRank = holder.FirstPartnerSkillRank;
        card.SecondPartnerSkillRank = holder.SecondPartnerSkillRank;
        card.ThirdPartnerSkillRank = holder.ThirdPartnerSkillRank;
        return card;
    }
}
