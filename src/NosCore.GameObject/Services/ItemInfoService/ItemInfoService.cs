//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.FairyOptionService;
using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Algorithm.FairyExperienceService;
using NosCore.Algorithm.MateExperienceService;
using NosCore.Algorithm.SpExperienceService;
using NosCore.Algorithm.SpecialistPointService;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.FairyBeadService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.RuneService;
using NosCore.GameObject.Services.ShellUpgradeOptionService;
using NosCore.GameObject.Services.SpecialistCardService;
using NosCore.GameObject.Services.SpecialistHolderService;
using NodaTime;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.SkillService;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Mates;

namespace NosCore.GameObject.Services.ItemInfoService;

public sealed class ItemInfoService(
    List<SkillDto> skills,
    ISpExperienceService spExperienceService,
    ISpecialistPointService specialistPointService,
    ISpecialistCardService specialistCardService,
    ISpecialistHolderService specialistHolderService,
    IFairyBeadService fairyBeadService,
    IFairyExperienceService fairyExperienceService,
    IRuneEffectService runeEffects,
    IShellUpgradeOptionService shellUpgradeOptions,
    IPartnerSkillCatalog partnerSkillCatalog,
    IMateExperienceService mateExperienceService,
    IClock clock) : IItemInfoService
{
    private const byte PetBeadSubType = 0;
    private const byte PartnerBeadSubType = 1;

    private const int ListedSpecialistSkills = 10;
    private const byte PartnerSpecialistSubType = 4;

    private const byte AdventurerClass = 1;
    private const byte SwordsmanClass = 2;
    private const byte ArcherClass = 4;
    private const byte MagicianClass = 8;

    public IPacket? GenerateInfo(IItemInstance itemInstance, SpecialistLevelBoost boost = default)
    {
        return itemInstance switch
        {
            SpecialistInstance { Item.ItemSubType: PartnerSpecialistSubType } partnerCard => GeneratePartnerSpecialistInfo(partnerCard),
            SpecialistInstance specialist => GenerateSpecialistInfo(specialist, boost),
            BoxInstance holder when specialistHolderService.IsSpecialistHolder(holder) => GenerateHolderInfo(holder),
            BoxInstance holder when specialistHolderService.IsPartnerSpecialistHolder(holder) => GeneratePartnerHolderInfo(holder),
            BoxInstance bead when fairyBeadService.IsFairyBead(bead) => GenerateFairyBeadInfo(bead),
            BoxInstance { Item: { ItemType: ItemType.Box, ItemSubType: PetBeadSubType or PartnerBeadSubType } } bead
                when (BoxItemEffectType)bead.Item.Effect == BoxItemEffectType.NosMateHolder => GenerateNosMateBeadInfo(bead),
            WearableInstance { Item.ItemType: ItemType.Shell } shell => GenerateShellInfo(shell),
            WearableInstance wearable => wearable.Item.EquipmentSlot switch
            {
                EquipmentType.MainWeapon or EquipmentType.SecondaryWeapon => GenerateWeaponInfo(wearable),
                EquipmentType.Armor => GenerateArmorInfo(wearable),
                EquipmentType.Gloves or EquipmentType.Boots or EquipmentType.Hat or EquipmentType.Mask => GenerateAccessoryInfo(wearable),
                EquipmentType.CostumeSuit => GenerateCostumeInfo(wearable),
                EquipmentType.CostumeHat or EquipmentType.WeaponSkin or EquipmentType.WingSkin => GenerateCostumeHatInfo(wearable),
                EquipmentType.Amulet => new EInfoAmuletPacket
                {
                    ItemVNum = wearable.ItemVNum,
                    IsLimited = wearable.IsLimited,
                    LevelMinimum = wearable.Item.LevelMinimum,
                    RemainingTime = RemainingSeconds(wearable) * 10,
                    Price = wearable.Item.Price,
                },
                EquipmentType.MiniPet => new EInfoAmuletPacket
                {
                    ItemVNum = wearable.ItemVNum,
                    LevelMinimum = wearable.Item.LevelMinimum,
                    RemainingHours = RemainingHours(wearable) ?? 0,
                    Price = wearable.Item.Price,
                },
                EquipmentType.Necklace or EquipmentType.Ring or EquipmentType.Bracelet => GenerateJewelryInfo(wearable),
                EquipmentType.Fairy => GenerateFairyInfo(wearable),
                _ => null
            },
            _ => null
        };
    }

    private EInfoWeaponPacket GenerateWeaponInfo(WearableInstance weapon)
    {
        var item = weapon.Item;
        var values = weapon.ValuesItem;
        var options = shellUpgradeOptions.Describe(weapon);
        var runes = runeEffects.Describe(weapon);
        return new EInfoWeaponPacket
        {
            Type = (item.EquipmentSlot, item.Class) switch
            {
                (EquipmentType.MainWeapon, ArcherClass) => EInfoPacketType.MainWeaponArcher,
                (EquipmentType.MainWeapon, MagicianClass) => EInfoPacketType.MainWeaponMagician,
                (EquipmentType.SecondaryWeapon, AdventurerClass or SwordsmanClass) => EInfoPacketType.MainWeaponArcher,
                _ => EInfoPacketType.WeaponDefault
            },
            ItemVNum = weapon.ItemVNum,
            IsLimited = weapon.IsLimited,
            Rare = weapon.Rare,
            Upgrade = weapon.Upgrade,
            IsFixed = weapon.IsFixed ?? false,
            LevelMinimum = values.LevelMinimum,
            DamageMinimum = (short)(values.DamageMinimum + (weapon.DamageMinimum ?? 0)),
            DamageMaximum = (short)(values.DamageMaximum + (weapon.DamageMaximum ?? 0)),
            HitRate = (short)(values.HitRate + (weapon.HitRate ?? 0)),
            CriticalLuckRate = (short)(values.CriticalLuckRate + (weapon.CriticalLuckRate ?? 0)),
            CriticalRate = (short)(values.CriticalRate + (weapon.CriticalRate ?? 0)),
            Ammo = weapon.Ammo ?? 0,
            MaximumAmmo = item.MaximumAmmo,
            Price = item.Price,
            Unknown = weapon.HoldingVNum ?? -1,
            ShellRarity = weapon.ShellRarity ?? 0,
            ShellLevel = shellUpgradeOptions.GetShownLevel(weapon),
            BoundCharacterId = weapon.BoundCharacterId ?? 0,
            ShellOptionCount = (byte)options.Count,
            ShellOptions = options,
            RuneUpgrade = runes.Count > 0 ? weapon.RuneLevel() : null,
            IsRuneDamaged = runes.Count > 0 ? weapon.IsRuneDamaged : null,
            RuneCount = runes.Count > 0 ? (byte)runes.Count : null,
            Runes = runes.Count > 0 ? runes : null,
            PityGauge = weapon.PityGauge,
        };
    }

    private EInfoArmorPacket GenerateArmorInfo(WearableInstance armor)
    {
        var item = armor.Item;
        var values = armor.ValuesItem;
        var options = shellUpgradeOptions.Describe(armor);
        var runes = runeEffects.Describe(armor);
        return new EInfoArmorPacket
        {
            ItemVNum = armor.ItemVNum,
            IsLimited = armor.IsLimited,
            Rare = armor.Rare,
            Upgrade = armor.Upgrade,
            IsFixed = armor.IsFixed ?? false,
            LevelMinimum = values.LevelMinimum,
            CloseDefence = (short)(values.CloseDefence + (armor.CloseDefence ?? 0)),
            DistanceDefence = (short)(values.DistanceDefence + (armor.DistanceDefence ?? 0)),
            MagicDefence = (short)(values.MagicDefence + (armor.MagicDefence ?? 0)),
            DefenceDodge = (short)(values.DefenceDodge + (armor.DefenceDodge ?? 0)),
            Price = item.Price,
            Unknown = armor.HoldingVNum ?? -1,
            ShellRarity = armor.ShellRarity ?? 0,
            ShellLevel = shellUpgradeOptions.GetShownLevel(armor),
            BoundCharacterId = armor.BoundCharacterId ?? 0,
            ShellOptionCount = (byte)options.Count,
            ShellOptions = options,
            RuneUpgrade = runes.Count > 0 ? armor.RuneLevel() : null,
            IsRuneDamaged = runes.Count > 0 ? armor.IsRuneDamaged : null,
            RuneCount = runes.Count > 0 ? (byte)runes.Count : null,
            Runes = runes.Count > 0 ? runes : null,
            PityGauge = armor.PityGauge,
        };
    }

    private EInfoAccessoryPacket GenerateAccessoryInfo(WearableInstance accessory)
    {
        var item = accessory.Item;
        return new EInfoAccessoryPacket
        {
            ItemVNum = accessory.ItemVNum,
            IsLimited = accessory.IsLimited,
            LevelMinimum = item.LevelMinimum,
            CloseDefence = (short)(item.CloseDefence + (accessory.CloseDefence ?? 0)),
            DistanceDefence = (short)(item.DistanceDefence + (accessory.DistanceDefence ?? 0)),
            MagicDefence = (short)(item.MagicDefence + (accessory.MagicDefence ?? 0)),
            DefenceDodge = (short)(item.DefenceDodge + (accessory.DefenceDodge ?? 0)),
            FireResistance = (short)(item.FireResistance + (accessory.FireResistance ?? 0)),
            WaterResistance = (short)(item.WaterResistance + (accessory.WaterResistance ?? 0)),
            LightResistance = (short)(item.LightResistance + (accessory.LightResistance ?? 0)),
            DarkResistance = (short)(item.DarkResistance + (accessory.DarkResistance ?? 0)),
            Price = item.Price,
            Upgrade = accessory.Upgrade,
            RemainingHours = RemainingHours(accessory),
        };
    }

    private EInfoCostumePacket GenerateCostumeInfo(WearableInstance costume)
    {
        var item = costume.Item;
        return new EInfoCostumePacket
        {
            ItemVNum = costume.ItemVNum,
            IsLimited = costume.IsLimited,
            Rare = costume.Rare,
            Upgrade = costume.Upgrade,
            IsFixed = costume.IsFixed ?? false,
            LevelMinimum = item.LevelMinimum,
            CloseDefence = (short)(item.CloseDefence + (costume.CloseDefence ?? 0)),
            DistanceDefence = (short)(item.DistanceDefence + (costume.DistanceDefence ?? 0)),
            MagicDefence = (short)(item.MagicDefence + (costume.MagicDefence ?? 0)),
            DefenceDodge = (short)(item.DefenceDodge + (costume.DefenceDodge ?? 0)),
            Price = item.Price,
            TradeRestriction = TradeRestriction(costume),
            RemainingHours = RemainingHours(costume),
            AppearanceVNum = costume.AppearanceVNum ?? 0,
        };
    }

    private EInfoCostumeHatPacket GenerateCostumeHatInfo(WearableInstance costume)
    {
        var item = costume.Item;
        return new EInfoCostumeHatPacket
        {
            ItemVNum = costume.ItemVNum,
            IsLimited = costume.IsLimited,
            LevelMinimum = item.LevelMinimum,
            CloseDefence = (short)(item.CloseDefence + (costume.CloseDefence ?? 0)),
            DistanceDefence = (short)(item.DistanceDefence + (costume.DistanceDefence ?? 0)),
            MagicDefence = (short)(item.MagicDefence + (costume.MagicDefence ?? 0)),
            DefenceDodge = (short)(item.DefenceDodge + (costume.DefenceDodge ?? 0)),
            FireResistance = (short)(item.FireResistance + (costume.FireResistance ?? 0)),
            WaterResistance = (short)(item.WaterResistance + (costume.WaterResistance ?? 0)),
            LightResistance = (short)(item.LightResistance + (costume.LightResistance ?? 0)),
            DarkResistance = (short)(item.DarkResistance + (costume.DarkResistance ?? 0)),
            Price = item.Price,
            TradeRestriction = TradeRestriction(costume),
            RemainingHours = RemainingHours(costume),
            AppearanceVNum = costume.AppearanceVNum ?? 0,
        };
    }

    private static TradeRestriction TradeRestriction(IItemInstance item) =>
        !item.CanChangeHands() ? Packets.Enumerations.TradeRestriction.NotTradable
        : item.Item.RequireBinding ? Packets.Enumerations.TradeRestriction.TradableUntilEquipped
        : Packets.Enumerations.TradeRestriction.None;

    // A worn time-limited item counts down from its delete time; one never worn still has its whole validity.
    private long RemainingSeconds(IItemInstance item) => item.ItemDeleteTime is { } deleteTime
        ? Math.Max(0, (long)(deleteTime - clock.GetCurrentInstant()).TotalSeconds)
        : item.Item.ItemValidTime;

    private int? RemainingHours(IItemInstance item) =>
        item.ItemDeleteTime == null && item.Item.ItemValidTime <= 0 ? null : (int)(RemainingSeconds(item) / 3600);

    private EInfoSpecialistHolderPacket GenerateHolderInfo(BoxInstance holder)
    {
        if ((holder.HoldingVNum ?? 0) == 0)
        {
            return new EInfoSpecialistHolderPacket { ItemVNum = holder.ItemVNum, IsLimited = holder.IsLimited };
        }

        var card = GenerateSpecialistInfo(specialistHolderService.TakeOut(holder));
        return new EInfoSpecialistHolderPacket
        {
            ItemVNum = holder.ItemVNum,
            IsLimited = holder.IsLimited,
            IsFull = true,
            HoldingVNum = card.ItemVnum,
            SpLevel = card.SpLevel,
            Xp = card.Xp,
            XpMaximum = card.SpXpData,
            Upgrade = card.Upgrade,
            SlHit = card.SlHit,
            SlDefence = card.SlDefense,
            SlElement = card.SlElement,
            SlHp = card.SlHp,
            FreePoints = card.FreeSpPoints,
            SpStoneUpgrade = card.SpStoneUpgrade,
            FireResistance = card.FireResistance,
            WaterResistance = card.WaterResistance,
            LightResistance = card.LightResistance,
            DarkResistance = card.DarkResistance,
            AttackPoints = card.AttackPoints,
            DefencePoints = card.DefensePoints,
            ElementPoints = card.ElementPoints,
            HpMpPoints = card.HpMpPoints,
            FirePoints = card.SpFireResistance,
            WaterPoints = card.SpWaterResistance,
            LightPoints = card.SpLightResistance,
            DarkPoints = card.SpDarkResistance,
        };
    }

    private EInfoPartnerSpecialistHolderPacket GeneratePartnerHolderInfo(BoxInstance holder)
    {
        if ((holder.HoldingVNum ?? 0) == 0)
        {
            return new EInfoPartnerSpecialistHolderPacket { ItemVNum = holder.ItemVNum, IsLimited = holder.IsLimited };
        }

        var card = GeneratePartnerSpecialistInfo(specialistHolderService.TakeOut(holder));
        return new EInfoPartnerSpecialistHolderPacket
        {
            ItemVNum = holder.ItemVNum,
            IsLimited = holder.IsLimited,
            IsFull = true,
            HoldingVNum = card.ItemVNum,
            Element = card.Element,
            Skill1VNum = (short?)card.Skill1?.SkillId,
            Skill1Rank = (byte?)card.Skill1?.Rank,
            Skill2VNum = (short?)card.Skill2?.SkillId,
            Skill2Rank = (byte?)card.Skill2?.Rank,
            Skill3VNum = (short?)card.Skill3?.SkillId,
            Skill3Rank = (byte?)card.Skill3?.Rank,
            Upgrade = card.Upgrade,
            AttackPoints = card.AttackPoints,
            DefencePoints = card.DefencePoints,
            CriticalDamageReductionPoints = card.CriticalDamageReductionPoints,
            HpMpPoints = card.HpMpPoints,
            FirePoints = card.FirePoints,
            WaterPoints = card.WaterPoints,
            LightPoints = card.LightPoints,
            DarkPoints = card.DarkPoints,
        };
    }

    private EInfoFairyPacket GenerateFairyInfo(WearableInstance fairy)
    {
        var options = fairy.GenerateFairyOptions();
        var experience = fairy.Xp ?? 0;
        return new EInfoFairyPacket
        {
            ItemVNum = fairy.ItemVNum,
            IsLimited = fairy.IsLimited,
            Element = fairy.Item.Element,
            ElementRate = (short)fairy.FairyLevel,
            Experience = experience,
            Price = fairy.Item.Price,
            Unknown2 = (byte)TradeRestriction(fairy),
            // 2 shows the monsters left to the next level, 1 that the highest level is reached.
            Unknown3 = (byte)(fairy.CanGrow ? 2 : 1),
            ExperienceLeft = Math.Max(0, fairyExperienceService.GetFairyExperience((byte)fairy.FairyLevel) - experience),
            BoundCharacterId = fairy.BoundCharacterId ?? 0,
            IsRestored = fairy.IsRestored,
            IsOvercharged = fairy.IsOvercharged,
            OptionCount = options.Count > 0 ? (byte)options.Count : null,
            Options = options.Count > 0 ? options : null,
        };
    }

    private EInfoFairyBeadPacket GenerateFairyBeadInfo(BoxInstance bead)
    {
        if ((bead.HoldingVNum ?? 0) == 0)
        {
            return new EInfoFairyBeadPacket { ItemVNum = bead.ItemVNum, IsLimited = bead.IsLimited };
        }

        var fairy = fairyBeadService.TakeOut(bead);
        var options = fairy.GenerateFairyOptions();
        return new EInfoFairyBeadPacket
        {
            ItemVNum = bead.ItemVNum,
            IsLimited = bead.IsLimited,
            IsFull = true,
            HoldingVNum = fairy.ItemVNum,
            ElementRate = (short)(fairy.Item.ElementRate + (fairy.ElementRate ?? 0)),
            IsRestored = fairy.IsRestored,
            IsOvercharged = fairy.IsOvercharged,
            OptionCount = (byte)options.Count,
            Options = options,
        };
    }

    // A bead keeps its NosMate's level but not its experience, which starts again when the NosMate is released.
    private EInfoNosMateHolderPacket GenerateNosMateBeadInfo(BoxInstance bead)
    {
        if (bead.HoldingVNum is not > 0)
        {
            return new EInfoNosMateHolderPacket { ItemVNum = bead.ItemVNum, IsLimited = bead.IsLimited };
        }

        var isPet = bead.Item.ItemSubType == PetBeadSubType;
        return new EInfoNosMateHolderPacket
        {
            ItemVNum = bead.ItemVNum,
            IsLimited = bead.IsLimited,
            IsFull = true,
            HoldingVNum = bead.HoldingVNum,
            Level = bead.SpLevel,
            Xp = 0,
            XpMaximum = isPet ? mateExperienceService.GetPetExperience(bead.SpLevel) : mateExperienceService.GetPartnerExperience(bead.SpLevel),
            AttackLevel = bead.SpDamage,
            DefenceLevel = bead.SpDefence,
            StarRating = isPet ? bead.HoldingStarRating : null,
        };
    }

    private PslInfoPacket GeneratePartnerSpecialistInfo(SpecialistInstance card)
    {
        var item = card.Item;
        var cardSkills = partnerSkillCatalog.CardSkills(card);
        return new PslInfoPacket
        {
            ItemVNum = card.ItemVNum,
            Element = (ElementType)item.Element,
            ElementRate = item.ElementRate,
            LevelMinimum = item.LevelMinimum,
            Speed = item.Speed,
            FireResistance = item.FireResistance,
            WaterResistance = item.WaterResistance,
            LightResistance = item.LightResistance,
            DarkResistance = item.DarkResistance,
            Skill1 = card.PartnerSkillDetails(cardSkills, 0),
            Skill2 = card.PartnerSkillDetails(cardSkills, 1),
            Skill3 = card.PartnerSkillDetails(cardSkills, 2),
            Upgrade = card.Upgrade,
            AttackPoints = card.SpDamage,
            DefencePoints = card.SpDefence,
            CriticalDamageReductionPoints = card.SpElement,
            HpMpPoints = card.SpHp,
            FirePoints = card.SpFire,
            WaterPoints = card.SpWater,
            LightPoints = card.SpLight,
            DarkPoints = card.SpDark,
        };
    }

    private EInfoShellPacket GenerateShellInfo(WearableInstance shell)
    {
        var options = shellUpgradeOptions.Describe(shell);
        return new EInfoShellPacket
        {
            ItemVNum = shell.ItemVNum,
            IsLimited = shell.IsLimited,
            Level = shell.Upgrade,
            Rare = shell.Rare,
            Price = shell.Item.Price,
            ShellOptionCount = (byte)options.Count,
            ShellOptions = options,
        };
    }

    private EInfoJewelryPacket GenerateJewelryInfo(WearableInstance jewel)
    {
        var options = (jewel.EquipmentOptions ?? [])
            .OrderBy(o => o.Level)
            .Select(o => new EInfoCellonOptionSubPacket { Type = o.Type, Level = o.Level, Value = o.Value })
            .ToList();
        return new EInfoJewelryPacket
        {
            ItemVNum = jewel.ItemVNum,
            IsLimited = jewel.IsLimited,
            LevelMinimum = jewel.Item.LevelMinimum,
            MaxCellonLevel = jewel.Item.MaxCellonLvl,
            MaxCellon = jewel.Item.MaxCellon,
            CellonOptionCount = (byte)options.Count,
            Price = jewel.Item.Price,
            CellonOptions = options,
        };
    }

    public SlInfoPacket GenerateSpecialistInfo(SpecialistInstance specialist, SpecialistLevelBoost boost = default)
    {
        var item = specialist.Item;
        var cardSkills = skills
            .Where(s => s.IsSpecialist() && s.UpgradeType == item.Morph && s.LevelMinimum <= specialist.SpLevel)
            .OrderBy(s => s.SkillVNum)
            .ToList();
        // The first skill is the card's basic attack, which the window does not list.
        var listed = cardSkills.Skip(1)
            .Where(s => s.SkillVNum <= cardSkills[0].SkillVNum + ListedSpecialistSkills)
            .Take(ListedSpecialistSkills)
            .Select(s => s.SkillVNum)
            .ToList();

        return new SlInfoPacket
        {
            InventoryType = PocketType.Equipment,
            ItemVnum = specialist.ItemVNum,
            ItemMorph = item.Morph,
            SpLevel = specialist.SpLevel,
            LevelJobMinimum = item.LevelJobMinimum,
            ReputationMinimum = item.ReputationMinimum,
            Speed = item.Speed,
            SpType = item.SpType,
            FireResistance = item.FireResistance,
            WaterResistance = item.WaterResistance,
            LightResistance = item.LightResistance,
            DarkResistance = item.DarkResistance,
            Xp = specialist.Xp ?? 0,
            SpXpData = spExperienceService.GetSpExperience(specialist.SpLevel, isSecondarySp: false),
            Skills = listed,
            TransportId = specialist.TransportId,
            FreeSpPoints = specialistCardService.GetFreePoints(specialist),
            SlHit = specialistPointService.GetAttackLevel(specialist.SlDamage),
            SlDefense = specialistPointService.GetDefenceLevel(specialist.SlDefence),
            SlElement = specialistPointService.GetElementLevel(specialist.SlElement),
            SlHp = specialistPointService.GetHpMpLevel(specialist.SlHp),
            ShellHit = boost.Attack,
            ShellDefense = boost.Defence,
            ShellElement = boost.Element,
            ShellHpMp = boost.HpMp,
            Upgrade = specialist.Upgrade,
            IsSpDestroyed = specialist.Rare == -2,
            SpStoneUpgrade = specialist.SpStoneUpgrade,
            AttackPoints = specialist.SpDamage,
            DefensePoints = specialist.SpDefence,
            ElementPoints = specialist.SpElement,
            HpMpPoints = specialist.SpHp,
            SpFireResistance = specialist.SpFire,
            SpWaterResistance = specialist.SpWater,
            SpLightResistance = specialist.SpLight,
            SpDarkResistance = specialist.SpDark,
        };
    }
}
