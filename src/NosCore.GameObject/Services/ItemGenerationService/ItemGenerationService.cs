//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Mapping;
using NosCore.Algorithm.RarityPointService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ShellOptionService;

namespace NosCore.GameObject.Services.ItemGenerationService
{
    public class ItemGenerationService(
        IItemCatalog itemCatalog,
        ILoggerFactory loggerFactory,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage,
        IRarityPointService rarityPoints, IRandomProvider random, List<TrainedSpecialistDto> trainedSpecialists,
        IChampionOptionService championOptions) : IItemGenerationService
    {
        public IItemInstance Convert(IItemInstanceDto k)
        {
            var item = itemCatalog.GetItem(k.ItemVNum)
                ?? throw new InvalidOperationException(logLanguage[LogLanguageKey.UNBOUND_ITEM_DETECTED]);
            IItemInstance instance = k switch
            {
                BoxInstanceDto _ => new BoxInstance(item),
                SpecialistInstanceDto _ => new SpecialistInstance(item),
                WearableInstanceDto _ => new WearableInstance(item, loggerFactory.CreateLogger<WearableInstance>(), logLanguage),
                UsableInstanceDto _ => new UsableInstance(item),
                _ => new ItemInstance(item)
            };
            GameObjectMapper.CopyTo(k, instance);
            // A card's first level is 1; one stored at 0 would have no experience to reach its next.
            if (instance is SpecialistInstance { SpLevel: 0 } specialist)
            {
                specialist.SpLevel = 1;
            }

            if (instance is WearableInstance { HoldingVNum: { } original } gear)
            {
                gear.MadeFrom = itemCatalog.GetItem(original);
            }

            return instance;
        }

        public IItemInstance Create(short itemToCreateVNum) => Create(itemToCreateVNum, 1);

        public IItemInstance Create(short itemToCreateVNum, short amount) => Create(itemToCreateVNum, amount, 0);

        public IItemInstance Create(short itemToCreateVNum, short amount, sbyte rare) => Create(itemToCreateVNum, amount, rare, 0);

        public IItemInstance Create(short itemToCreateVNum, short amount, sbyte rare, byte upgrade)
            => Create(itemToCreateVNum, amount, rare, upgrade, 0);

        public IItemInstance Create(short itemToCreateVNum, short amount, sbyte rare, byte upgrade, byte design)
            => Generate(itemToCreateVNum, amount, rare, upgrade, design);

        public IItemInstance Generate(short itemToCreateVNum, short amount, sbyte rare, byte upgrade, byte design)
        {
            var itemToCreate = itemCatalog.GetItem(itemToCreateVNum)
                ?? throw new InvalidOperationException(logLanguage[LogLanguageKey.UNBOUND_ITEM_DETECTED]);
            switch (itemToCreate.Type)
            {
                case NoscorePocketType.Miniland:
                    return new ItemInstance(itemToCreate)
                    {
                        Amount = amount,
                        DurabilityPoint = itemToCreate.MinilandObjectPoint / 2
                    };

                case NoscorePocketType.Equipment:
                    switch (itemToCreate.ItemType)
                    {
                        case ItemType.Specialist:
                            var trained = trainedSpecialists.Find(s => s.ItemVNum == itemToCreateVNum);
                            return new SpecialistInstance(itemToCreate)
                            {
                                SpLevel = trained?.SpLevel ?? 1,
                                Amount = amount,
                                Design = design,
                                Upgrade = Math.Max(upgrade, trained?.Upgrade ?? 0),
                                SlDamage = trained?.SlDamage ?? 0,
                                SlDefence = trained?.SlDefence ?? 0,
                                SlElement = trained?.SlElement ?? 0,
                                SlHp = trained?.SlHp ?? 0
                            };
                        case ItemType.Box:
                            return new BoxInstance(itemToCreate)
                            {
                                Amount = amount,
                                Rare = rare,
                                Upgrade = upgrade,
                                Design = design
                            };
                        default:
                            var wear = new WearableInstance(itemToCreate, loggerFactory.CreateLogger<WearableInstance>(), logLanguage)
                            {
                                Amount = amount,
                                Rare = rare,
                                Upgrade = upgrade,
                                Design = design
                            };
                            if (wear.Rare != 0 && itemToCreate.EquipmentSlot is EquipmentType.MainWeapon or EquipmentType.SecondaryWeapon or EquipmentType.Armor)
                            {
                                wear.SetRarityPoint(rarityPoints, random);
                            }

                            if (wear.Rare > 0)
                            {
                                championOptions.RollFor(wear);
                            }

                            if (itemToCreate.Effect is ItemEffectType.RedAmulet or ItemEffectType.BlueAmulet
                                or ItemEffectType.ReinforcementAmulet or ItemEffectType.Heroic or ItemEffectType.RandomHeroic
                                or ItemEffectType.HeroicProtectionAmulet or ItemEffectType.WeaponReinforcementAmulet
                                or ItemEffectType.ArmorReinforcementAmulet or ItemEffectType.WeaponBettingProtectionAmulet
                                or ItemEffectType.ArmorBettingProtectionAmulet)
                            {
                                wear.DurabilityPoint = itemToCreate.EffectValue;
                            }
                            return wear;
                    }

                default:
                    return new ItemInstance(itemToCreate)
                    {
                        Amount = amount
                    };
            }
        }
    }
}
