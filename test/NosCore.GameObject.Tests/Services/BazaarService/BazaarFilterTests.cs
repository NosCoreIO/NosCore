//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Bazaar;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BazaarService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using System.Collections.Generic;

namespace NosCore.GameObject.Tests.Services.BazaarService
{
    [TestClass]
    public class BazaarFilterTests
    {
        private const short HeldCard = 50;

        private readonly Dictionary<short, ItemDto> Catalog = new()
        {
            [HeldCard] = new Item { VNum = HeldCard, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist, Morph = 2 },
        };

        private bool Matches(BazaarFilter filter, ItemDto item, ItemInstanceDto? instance = null) =>
            filter.Matches(instance ?? new ItemInstanceDto { ItemVNum = item.VNum }, item, Catalog);

        private static BazaarFilter Filter(BazaarListType type, byte subType = 0, byte level = 0, byte rare = 0, byte upgrade = 0) =>
            new(type, subType, level, rare, upgrade);

        private static Item Equipment(ItemType type, byte subType = 0) =>
            new() { VNum = 1, Type = NoscorePocketType.Equipment, ItemType = type, ItemSubType = subType };

        [TestMethod]
        public void AnArmorMatchesItsClassLevelRareAndUpgrade()
        {
            var armor = Equipment(ItemType.Armor);
            armor.Class = (byte)(1 << (byte)CharacterClassType.Mage);
            armor.LevelMinimum = 35;
            var instance = new ItemInstanceDto { ItemVNum = 1, Rare = 4, Upgrade = 6 };

            Assert.IsTrue(Matches(Filter(BazaarListType.Armor, subType: 3, level: 4, rare: 5, upgrade: 7), armor, instance));
            Assert.IsFalse(Matches(Filter(BazaarListType.Armor, subType: 1), armor, instance));
            Assert.IsFalse(Matches(Filter(BazaarListType.Armor, level: 3), armor, instance));
            Assert.IsFalse(Matches(Filter(BazaarListType.Armor, rare: 4), armor, instance));
            Assert.IsFalse(Matches(Filter(BazaarListType.Armor, upgrade: 6), armor, instance));
            Assert.IsFalse(Matches(Filter(BazaarListType.Weapon), armor, instance));
        }

        [TestMethod]
        public void TheAdventurerAndMartialArtistClassFiltersFollowTheSpecialistClasses()
        {
            var weapon = Equipment(ItemType.Weapon);
            weapon.Class = (byte)((1 << (byte)CharacterClassType.Adventurer) | (1 << (byte)CharacterClassType.MartialArtist));

            Assert.IsTrue(Matches(Filter(BazaarListType.Weapon, subType: 4), weapon));
            Assert.IsTrue(Matches(Filter(BazaarListType.Weapon, subType: 5), weapon));
            Assert.IsFalse(Matches(Filter(BazaarListType.Weapon, subType: 2), weapon));
            Assert.IsFalse(Matches(Filter(BazaarListType.Weapon, subType: 6), weapon));
        }

        [TestMethod]
        public void TheHeroicLevelFilterOnlyKeepsHeroicItems()
        {
            var heroic = Equipment(ItemType.Weapon);
            heroic.IsHeroic = true;
            var plain = Equipment(ItemType.Weapon);
            plain.LevelMinimum = 99;

            Assert.IsTrue(Matches(Filter(BazaarListType.Weapon, level: 11), heroic));
            Assert.IsFalse(Matches(Filter(BazaarListType.Weapon, level: 11), plain));
            Assert.IsTrue(Matches(Filter(BazaarListType.Weapon, level: 10), plain));
        }

        [TestMethod]
        [DataRow(BazaarEquipmentType.Hat, EquipmentType.Hat)]
        [DataRow(BazaarEquipmentType.Mask, EquipmentType.Mask)]
        [DataRow(BazaarEquipmentType.Gloves, EquipmentType.Gloves)]
        [DataRow(BazaarEquipmentType.Boots, EquipmentType.Boots)]
        [DataRow(BazaarEquipmentType.CostumeSuit, EquipmentType.CostumeSuit)]
        [DataRow(BazaarEquipmentType.CostumeHat, EquipmentType.CostumeHat)]
        public void EachFashionSlotFilterKeepsItsSlot(BazaarEquipmentType filter, EquipmentType slot)
        {
            var fashion = Equipment(ItemType.Fashion);
            fashion.EquipmentSlot = slot;
            var other = Equipment(ItemType.Fashion);
            other.EquipmentSlot = EquipmentType.Fairy;

            Assert.IsTrue(Matches(Filter(BazaarListType.Equipment, (byte)filter), fashion));
            Assert.IsFalse(Matches(Filter(BazaarListType.Equipment, (byte)filter), other));
        }

        [TestMethod]
        public void AnUnknownFashionSlotFilterKeepsNothing()
        {
            var hat = Equipment(ItemType.Fashion);
            hat.EquipmentSlot = EquipmentType.Hat;

            Assert.IsFalse(Matches(Filter(BazaarListType.Equipment, 9), hat));
            Assert.IsTrue(Matches(Filter(BazaarListType.Equipment), hat));
        }

        [TestMethod]
        [DataRow(BazaarJeweleryType.Necklace, EquipmentType.Necklace)]
        [DataRow(BazaarJeweleryType.Ring, EquipmentType.Ring)]
        [DataRow(BazaarJeweleryType.Bracelet, EquipmentType.Bracelet)]
        [DataRow(BazaarJeweleryType.Fairy, EquipmentType.Fairy)]
        [DataRow(BazaarJeweleryType.Amulet, EquipmentType.Amulet)]
        public void EachJewelerySlotFilterKeepsItsSlot(BazaarJeweleryType filter, EquipmentType slot)
        {
            var jewel = Equipment(ItemType.Jewelery);
            jewel.EquipmentSlot = slot;
            var other = Equipment(ItemType.Jewelery);
            other.EquipmentSlot = EquipmentType.Hat;

            Assert.IsTrue(Matches(Filter(BazaarListType.Jewelery, (byte)filter), jewel));
            Assert.IsFalse(Matches(Filter(BazaarListType.Jewelery, (byte)filter), other));
            Assert.IsFalse(Matches(Filter(BazaarListType.Jewelery, 9), jewel));
        }

        [TestMethod]
        public void ASpecialistFilterReadsTheHeldCardMorph()
        {
            var holder = Equipment(ItemType.Box, 2);
            var held = new BoxInstanceDto { ItemVNum = 1, HoldingVNum = HeldCard, SpLevel = 25 };
            var empty = new BoxInstanceDto { ItemVNum = 1 };

            Assert.IsTrue(Matches(Filter(BazaarListType.Specialist, 4), holder, held));
            Assert.IsFalse(Matches(Filter(BazaarListType.Specialist, 2), holder, held));
            Assert.IsTrue(Matches(Filter(BazaarListType.Specialist, 1), holder, empty));
            Assert.IsFalse(Matches(Filter(BazaarListType.Specialist, 1), holder, held));
            Assert.IsFalse(Matches(Filter(BazaarListType.Specialist, 4), holder, empty));
            Assert.IsTrue(Matches(Filter(BazaarListType.Specialist, level: 3), holder, held));
            Assert.IsFalse(Matches(Filter(BazaarListType.Specialist, level: 2), holder, held));
        }

        [TestMethod]
        public void SpecialistFiltersPastTheListedOrderUseTheMorphPlusOne()
        {
            var holder = Equipment(ItemType.Box, 2);
            Catalog[51] = new Item { VNum = 51, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist, Morph = 20 };
            var held = new BoxInstanceDto { ItemVNum = 1, HoldingVNum = 51 };

            Assert.IsTrue(Matches(Filter(BazaarListType.Specialist, 21), holder, held));
            Assert.IsFalse(Matches(Filter(BazaarListType.Specialist, 20), holder, held));
        }

        [TestMethod]
        public void ASpecialistHolderWhoseCardIsUnknownIsNotListedUnderAClass()
        {
            var holder = Equipment(ItemType.Box, 2);
            var held = new BoxInstanceDto { ItemVNum = 1, HoldingVNum = 999 };

            Assert.IsFalse(Matches(Filter(BazaarListType.Specialist, 4), holder, held));
            Assert.IsTrue(Matches(Filter(BazaarListType.Specialist), holder, held));
        }

        [TestMethod]
        public void APartnerBoxIsSplitByWhetherItHoldsAPartner()
        {
            var bead = Equipment(ItemType.Box, 1);
            var full = new BoxInstanceDto { ItemVNum = 1, HoldingVNum = 300, SpLevel = 15 };
            var empty = new BoxInstanceDto { ItemVNum = 1 };

            Assert.IsTrue(Matches(Filter(BazaarListType.Npc, 2), bead, full));
            Assert.IsFalse(Matches(Filter(BazaarListType.Npc, 1), bead, full));
            Assert.IsTrue(Matches(Filter(BazaarListType.Npc, 1), bead, empty));
            Assert.IsFalse(Matches(Filter(BazaarListType.Npc, 3), bead, full));
            Assert.IsTrue(Matches(Filter(BazaarListType.Npc, level: 2), bead, full));
            Assert.IsFalse(Matches(Filter(BazaarListType.Pet), bead, full));
            Assert.IsFalse(Matches(Filter(BazaarListType.Npc), bead));
        }

        [TestMethod]
        public void AShellMatchesItsSubTypeAndRare()
        {
            var shell = Equipment(ItemType.Shell, 1);
            var instance = new ItemInstanceDto { ItemVNum = 1, Rare = 3 };

            Assert.IsTrue(Matches(Filter(BazaarListType.Shell, 2, rare: 4), shell, instance));
            Assert.IsFalse(Matches(Filter(BazaarListType.Shell, 1), shell, instance));
            Assert.IsFalse(Matches(Filter(BazaarListType.Shell, rare: 3), shell, instance));
            Assert.IsFalse(Matches(Filter(BazaarListType.Shell), Equipment(ItemType.Armor), instance));
        }

        [TestMethod]
        [DataRow(BazaarMainType.Main, ItemType.Main)]
        [DataRow(BazaarMainType.Upgrade, ItemType.Upgrade)]
        [DataRow(BazaarMainType.Production, ItemType.Production)]
        [DataRow(BazaarMainType.Special, ItemType.Special)]
        [DataRow(BazaarMainType.Potion, ItemType.Potion)]
        [DataRow(BazaarMainType.Event, ItemType.Event)]
        public void EachMainFilterKeepsItsItemType(BazaarMainType filter, ItemType type)
        {
            var item = new Item { VNum = 1, Type = NoscorePocketType.Main, ItemType = type };
            var other = new Item { VNum = 1, Type = NoscorePocketType.Main, ItemType = ItemType.Map };

            Assert.IsTrue(Matches(Filter(BazaarListType.Main, (byte)filter), item));
            Assert.IsFalse(Matches(Filter(BazaarListType.Main, (byte)filter), other));
            Assert.IsFalse(Matches(Filter(BazaarListType.Main, 9), item));
        }

        [TestMethod]
        [DataRow(BazaarUsableType.Food, ItemType.Food)]
        [DataRow(BazaarUsableType.Snack, ItemType.Snack)]
        [DataRow(BazaarUsableType.Magical, ItemType.Magical)]
        [DataRow(BazaarUsableType.Part, ItemType.Part)]
        [DataRow(BazaarUsableType.Teacher, ItemType.Teacher)]
        [DataRow(BazaarUsableType.Sell, ItemType.Sell)]
        public void EachUsableFilterKeepsItsItemType(BazaarUsableType filter, ItemType type)
        {
            var item = new Item { VNum = 1, Type = NoscorePocketType.Etc, ItemType = type };
            var other = new Item { VNum = 1, Type = NoscorePocketType.Etc, ItemType = ItemType.Ammo };

            Assert.IsTrue(Matches(Filter(BazaarListType.Usable, (byte)filter), item));
            Assert.IsFalse(Matches(Filter(BazaarListType.Usable, (byte)filter), other));
            Assert.IsFalse(Matches(Filter(BazaarListType.Usable, 9), item));
        }

        [TestMethod]
        public void TheOtherTabKeepsBoxesThatAreNotHolders()
        {
            var box = Equipment(ItemType.Box, 3);
            var holder = Equipment(ItemType.Box, 3);
            holder.Flag9 = true;

            Assert.IsTrue(Matches(Filter(BazaarListType.Other), box));
            Assert.IsFalse(Matches(Filter(BazaarListType.Other), holder));
        }

        [TestMethod]
        public void TheVehicleTabIsSplitByWhetherTheBoxHoldsAMount()
        {
            var box = Equipment(ItemType.Box, 4);
            var full = new BoxInstanceDto { ItemVNum = 1, HoldingVNum = 400 };

            Assert.IsTrue(Matches(Filter(BazaarListType.Vehicle, 2), box, full));
            Assert.IsFalse(Matches(Filter(BazaarListType.Vehicle, 1), box, full));
            Assert.IsFalse(Matches(Filter(BazaarListType.Vehicle), box));
        }

        [TestMethod]
        public void TheDefaultTabKeepsEverything()
        {
            Assert.IsTrue(Matches(Filter(BazaarListType.Default), Equipment(ItemType.Shell)));
        }
    }
}
