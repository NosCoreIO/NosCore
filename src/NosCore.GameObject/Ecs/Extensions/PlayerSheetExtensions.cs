//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.I18N;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;

namespace NosCore.GameObject.Ecs.Extensions;

public static class PlayerSheetExtensions
{
    /// <summary>
    /// Builds the player's map appearance packet, including faction and visible equipment.
    /// </summary>
    public static InPacket GenerateIn(this PlayerComponentBundle player)
    {
        var fairy = player.Inventory.LoadBySlotAndType(EquipmentType.Fairy, NoscorePocketType.Wear)?.ItemInstance as WearableInstance;
        return new InPacket
        {
            VisualType = VisualType.Player,
            Name = player.NamePrefix + player.Name,
            VisualId = player.VisualId,
            PositionX = player.PositionX,
            PositionY = player.PositionY,
            Direction = player.Direction,
            InCharacterSubPacket = new InCharacterSubPacket
            {
                Authority = player.Authority >= AuthorityType.Administrator ? AuthorityType.Administrator : AuthorityType.User,
                Gender = player.Gender,
                HairStyle = player.HairStyle,
                HairColor = player.ShownHairColor,
                Class = player.Class,
                Equipment = player.GetEquipmentSubPacket(),
                InAliveSubPacket = new InAliveSubPacket
                {
                    Hp = player.MaxHp > 0 ? (int)(player.Hp / (float)player.MaxHp * 100) : 100,
                    Mp = player.MaxMp > 0 ? (int)(player.Mp / (float)player.MaxMp * 100) : 100
                },
                IsSitting = player.IsSitting,
                GroupId = player.Group.Count == 1 ? null : player.Group.GroupId,
                Fairy = (byte)(fairy == null ? 0 : 4),
                FairyElement = (byte)(fairy?.Item.Element ?? 0),
                FairyBooster = false,
                FairyMorph = (byte)(fairy?.Item.Morph ?? 0),
                ShowInEffect = false,
                Morph = player.ShownMorph,
                WeaponUpgradeRareSubPacket = player.GetWeaponUpgradeRareSubPacket(),
                ArmorUpgradeRareSubPacket = player.GetArmorUpgradeRareSubPacket(),
                FamilySubPacket = player.Family is { } family
                    ? new FamilySubPacket { FamilyId = family.FamilyId, FamilyRank = player.FamilyRank() }
                    : null,
                FamilyName = player.Family?.Name,
                ReputIco = (short)player.ShownIcon,
                Invisible = player.Invisible,
                MorphUpgrade = player.UseSp ? player.MorphUpgrade : (byte)0,
                Faction = player.MapInstance is { IsAct4: true } ? player.Faction switch
                {
                    FactionType.Angel => InFactionType.Angel,
                    FactionType.Demon => InFactionType.Demon,
                    _ => InFactionType.None,
                } : InFactionType.None,
                MorphUpgrade2 = player.UseSp ? (byte)player.MorphDesign : (byte)0,
                Level = player.Level,
                FamilyLevel = player.Family?.FamilyLevel ?? 0,
                FamilyIcons = new List<byte> { 0, 0, 0 },
                ArenaWinner = false,
                Compliment = (short)(player.Authority >= AuthorityType.Moderator ? 500 : player.Compliment),
                Size = player.Size,
                HeroLevel = player.HeroLevel,
                Title = player.VisibleTitle
            }
        };
    }

    // The right-click info card for a player: class, level, family, worn gear, faction and PvP stats.
    public static TcInfoPacket GenerateReqInfo(this PlayerComponentBundle player,
        IGameLanguageLocalizer localizer, RegionType viewerLanguage)
    {
        var inv = player.Inventory;
        var weapon = (inv.LoadBySlotAndType(EquipmentType.MainWeapon, NoscorePocketType.Wear)
            ?.ItemInstance) as WearableInstance;
        var secondary = (inv.LoadBySlotAndType(EquipmentType.SecondaryWeapon, NoscorePocketType.Wear)
            ?.ItemInstance) as WearableInstance;
        var armor = (inv.LoadBySlotAndType(EquipmentType.Armor, NoscorePocketType.Wear)
            ?.ItemInstance) as WearableInstance;
        var fairy = (inv.LoadBySlotAndType(EquipmentType.Fairy, NoscorePocketType.Wear)
            ?.ItemInstance) as WearableInstance;

        return new TcInfoPacket
        {
            Level = player.Level,
            Name = player.Name,
            Element = (ElementType)(fairy?.Item?.Element ?? 0),
            ElementRate = (fairy?.ElementRate ?? 0) + (fairy?.Item?.ElementRate ?? 0),
            Class = player.Class,
            Gender = player.Gender,
            FamilyId = player.Family?.FamilyId,
            FamilyName = player.GenerateFamilyTag(localizer, viewerLanguage),
            ReputationIco = (ExtendedReputationType)player.ReputIcon,
            DignityIco = player.DignityIcon,
            HaveWeapon = weapon != null,
            WeaponRare = weapon?.Rare ?? 0,
            WeaponUpgrade = weapon?.Upgrade ?? 0,
            HaveSecondary = secondary != null,
            SecondaryRare = secondary?.Rare ?? 0,
            SecondaryUpgrade = secondary?.Upgrade ?? 0,
            HaveArmor = armor != null,
            ArmorRare = armor?.Rare ?? 0,
            ArmorUpgrade = armor?.Upgrade ?? 0,
            Act4Kill = player.Act4Kill,
            Act4Dead = player.Act4Dead,
            Reputation = player.Reputation,
            Morph = player.UseSp ? player.Morph : 0,
            TalentWin = player.TalentWin,
            TalentLose = player.TalentLose,
            TalentSurrender = player.TalentSurrender,
            MasterPoints = player.MasterPoints,
            Compliments = player.Compliment,
            Act4Points = player.Act4Points,
            IsPvpPrimary = false,
            IsPvpSecondary = false,
            IsPvpArmor = false,
            HeroLevel = player.HeroLevel,
            Biography = player.Biography,
        };
    }

    public static AtPacket GenerateAt(this PlayerComponentBundle player, short mapId, int music, MapType mapType)
    {
        return new AtPacket
        {
            CharacterId = player.VisualId,
            MapId = mapId,
            PositionX = player.PositionX,
            PositionY = player.PositionY,
            Direction = player.Direction,
            Unknown1 = 0,
            Music = music,
            MapType = mapType
        };
    }

    public static CInfoPacket GenerateCInfo(this PlayerComponentBundle player)
    {
        return new CInfoPacket
        {
            Name = player.NamePrefix + player.Name,
            Unknown1 = null,
            FamilyId = player.Family?.FamilyId,
            FamilyRank = player.FamilyRank(),
            FamilyName = player.Family?.Name,
            CharacterId = player.VisualId,
            Authority = player.Authority,
            Gender = player.Gender,
            HairStyle = player.HairStyle,
            HairColor = player.ShownHairColor,
            Class = player.Class,
            Icon = player.ShownIcon,
            Compliment = (short)(player.Authority == AuthorityType.Moderator ? 500 : player.Compliment),
            // c_info's morph is a short, too small for a monster look; the c_mode sent after it shows that.
            Morph = player.InMonsterForm ? (short)0 : (short)player.ShownMorph,
            Invisible = false,
            FamilyLevel = player.Family?.FamilyLevel ?? 0,
            MorphUpgrade = player.UseSp ? player.MorphUpgrade : (byte)0,
            ArenaWinner = false
        };
    }

    // The character window shows what combat uses, worn gear and active effects included. Combat
    // keeps a debuffed attack or defence below zero, but the window stops each at 0.
    public static ScPacket GenerateSc(this PlayerComponentBundle player, IBattleStatsProvider battleStatsProvider)
    {
        var stats = battleStatsProvider.GetStats(player);
        var (mainType, secondaryType) = player.Class switch
        {
            CharacterClassType.Archer => (AttackType.Ranged, AttackType.Melee),
            CharacterClassType.Mage => (AttackType.Magical, AttackType.Ranged),
            _ => (AttackType.Melee, AttackType.Ranged),
        };
        return new ScPacket
        {
            Type = mainType,
            MainWeaponUpgrade = (byte)stats.MeleeUpgrade,
            MinHit = Math.Max(0, stats.MinHit),
            MaxHit = Math.Max(0, stats.MaxHit),
            HitRate = stats.HitRate,
            CriticalHitRate = (short)stats.CriticalChance,
            CriticalHitMultiplier = stats.CriticalRate,
            Type2 = secondaryType,
            SecondaryWeaponUpgrade = (short)stats.RangedUpgrade,
            SecondaryMinHit = (short)Math.Max(0, stats.MinDistance),
            SecondaryMaxHit = (short)Math.Max(0, stats.MaxDistance),
            SecondaryHitRate = (short)stats.DistanceRate,
            SecondaryCriticalHitRate = (short)stats.DistanceCriticalChance,
            SecondaryCriticalHitMultiplier = (short)stats.DistanceCriticalRate,
            ArmorUpgrade = (byte)stats.DefenceUpgrade,
            Defence = (short)Math.Max(0, stats.Defence),
            DefenceRate = (short)stats.DefenceDodge,
            DistanceDefence = (short)Math.Max(0, stats.DistanceDefence),
            DistanceDefenceRate = (short)stats.DistanceDefenceDodge,
            MagicalDefence = (short)Math.Max(0, stats.MagicDefence),
            FireResistance = (short)stats.FireResistance,
            WaterResistance = (short)stats.WaterResistance,
            LightResistance = (short)stats.LightResistance,
            DarkResistance = (short)stats.DarkResistance,
        };
    }
}
