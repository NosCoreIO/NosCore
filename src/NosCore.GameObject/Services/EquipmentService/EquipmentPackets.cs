//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;

namespace NosCore.GameObject.Services.EquipmentService;

public static class EquipmentPackets
{
    public static UpgradeRareSubPacket GetWeaponUpgradeRareSubPacket(this PlayerComponentBundle player)
    {
        var weapon = player.Inventory.LoadBySlotAndType(EquipmentType.MainWeapon, NoscorePocketType.Wear);
        return new UpgradeRareSubPacket
        {
            Upgrade = weapon?.ItemInstance?.Upgrade ?? 0,
            Rare = (sbyte)(weapon?.ItemInstance?.Rare ?? 0)
        };
    }

    public static UpgradeRareSubPacket GetArmorUpgradeRareSubPacket(this PlayerComponentBundle player)
    {
        var armor = player.Inventory.LoadBySlotAndType(EquipmentType.Armor, NoscorePocketType.Wear);
        return new UpgradeRareSubPacket
        {
            Upgrade = armor?.ItemInstance?.Upgrade ?? 0,
            Rare = (sbyte)(armor?.ItemInstance?.Rare ?? 0)
        };
    }

    public static EqPacket GenerateEq(this PlayerComponentBundle player)
    {
        var look = player.Look;
        return new EqPacket
        {
            VisualId = player.VisualId,
            Visibility = (byte)look.Authority,
            Gender = look.Gender,
            HairStyle = look.HairStyle,
            Haircolor = look.HairColor,
            ClassType = look.Class,
            EqSubPacket = look.Equipment,
            WeaponUpgradeRarePacket = look.Weapon,
            ArmorUpgradeRarePacket = look.Armor,
            Size = look.Size
        };
    }

    public static EquipPacket GenerateEquipment(this PlayerComponentBundle player)
    {
        var inventory = player.Inventory;

        EquipmentSubPacket? GenerateEquipmentSubPacket(EquipmentType eqType)
        {
            var eq = inventory.LoadBySlotAndType(eqType, NoscorePocketType.Wear);
            if (eq == null)
            {
                return null;
            }

            return new EquipmentSubPacket
            {
                EquipmentType = eqType,
                VNum = eq.ItemInstance.ItemVNum,
                IsLimited = eq.ItemInstance.IsLimited,
                Rare = eq.ItemInstance.ShownRarity(),
                // The client reads a costume's upgrade as the item it looks like.
                Upgrade = (eq.ItemInstance as WearableInstance)?.AppearanceVNum
                    ?? (eq.ItemInstance.Item.IsColored ? eq.ItemInstance.Design : eq.ItemInstance.ShownUpgrade()),
                SecondUpgrade = eq.ItemInstance.ShownSecondUpgrade(player.CharacterId),
                RuneLevel = eq.ItemInstance.ShownRuneLevel()
            };
        }

        return new EquipPacket
        {
            WeaponUpgradeRareSubPacket = player.GetWeaponUpgradeRareSubPacket(),
            ArmorUpgradeRareSubPacket = player.GetArmorUpgradeRareSubPacket(),
            Armor = GenerateEquipmentSubPacket(EquipmentType.Armor),
            WeaponSkin = GenerateEquipmentSubPacket(EquipmentType.WeaponSkin),
            SecondaryWeapon = GenerateEquipmentSubPacket(EquipmentType.SecondaryWeapon),
            Sp = GenerateEquipmentSubPacket(EquipmentType.Sp),
            Amulet = GenerateEquipmentSubPacket(EquipmentType.Amulet),
            Boots = GenerateEquipmentSubPacket(EquipmentType.Boots),
            CostumeHat = GenerateEquipmentSubPacket(EquipmentType.CostumeHat),
            CostumeSuit = GenerateEquipmentSubPacket(EquipmentType.CostumeSuit),
            Fairy = GenerateEquipmentSubPacket(EquipmentType.Fairy),
            Gloves = GenerateEquipmentSubPacket(EquipmentType.Gloves),
            Hat = GenerateEquipmentSubPacket(EquipmentType.Hat),
            MainWeapon = GenerateEquipmentSubPacket(EquipmentType.MainWeapon),
            Mask = GenerateEquipmentSubPacket(EquipmentType.Mask),
            Necklace = GenerateEquipmentSubPacket(EquipmentType.Necklace),
            Ring = GenerateEquipmentSubPacket(EquipmentType.Ring),
            Bracelet = GenerateEquipmentSubPacket(EquipmentType.Bracelet),
            WingSkin = GenerateEquipmentSubPacket(EquipmentType.WingSkin),
            MiniPet = GenerateEquipmentSubPacket(EquipmentType.MiniPet)
        };
    }
}
