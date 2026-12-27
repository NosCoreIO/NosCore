//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.I18N;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using System;

namespace NosCore.GameObject.Ecs.Extensions;

public static class PlayerSheetExtensions
{
    // The right-click info card for a player: class, level, family, worn gear, faction and PvP stats.
    public static TcInfoPacket GenerateReqInfo(this PlayerComponentBundle player)
    {
        var inv = player.Inventory;
        var weapon = (inv.LoadBySlotAndType(EquipmentType.MainWeapon, NoscorePocketType.Wear)
            ?.ItemInstance) as WearableInstance;
        var secondary = (inv.LoadBySlotAndType(EquipmentType.SecondaryWeapon, NoscorePocketType.Wear)
            ?.ItemInstance) as WearableInstance;
        var armor = (inv.LoadBySlotAndType(EquipmentType.Armor, NoscorePocketType.Wear)
            ?.ItemInstance) as WearableInstance;
        var look = player.Look;

        return new TcInfoPacket
        {
            Level = player.Level,
            Name = player.Name,
            Element = look.FairyElement,
            ElementRate = look.FairyElementRate,
            Class = player.Class,
            Gender = player.Gender,
            FamilyId = player.Family?.FamilyId,
            FamilyRank = player.FamilyRank(),
            FamilyName = player.Family?.Name,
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
            CombatPointsLeft = player.Act4Points,
            MonthlyCombatPoints = player.Act4Points,
            Morph = player.UseSp ? player.Morph : 0,
            TalentWin = player.TalentWin,
            TalentLose = player.TalentLose,
            TalentSurrender = player.TalentSurrender,
            MasterPoints = player.MasterPoints,
            MasterEntries = player.MasterTicket,
            Compliments = player.Compliment,
            Act4Points = player.Act4Points,
            IsPvpPrimary = false,
            IsPvpSecondary = false,
            IsPvpArmor = false,
            HeroLevel = player.HeroLevel,
            Biography = player.Biography,
        };
    }

    public static ScrPacket GenerateScr(this PlayerComponentBundle player) => new()
    {
        Kills = player.Act4Kill,
        Deaths = player.Act4Dead,
        Compliments = player.Compliment,
        MonthlyCombatPoints = player.Act4Points,
        CombatPointsLeft = player.Act4Points,
    };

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
        var look = player.Look;
        return new CInfoPacket
        {
            Name = look.Name,
            Unknown1 = null,
            FamilyId = player.Family?.FamilyId,
            FamilyRank = player.FamilyRank(),
            FamilyName = player.Family?.Name,
            CharacterId = player.VisualId,
            Authority = look.Authority,
            Gender = look.Gender,
            HairStyle = look.HairStyle,
            HairColor = look.HairColor,
            Class = look.Class,
            Icon = look.Icon,
            Compliment = look.Compliment,
            // c_info's morph is a short, too small for a monster look; the c_mode sent after it shows that.
            Morph = look.Morph > short.MaxValue ? (short)0 : (short)look.Morph,
            Invisible = look.Invisible,
            FamilyLevel = player.Family?.FamilyLevel ?? 0,
            MorphUpgrade = look.MorphUpgrade,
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
        int Shown(int attack, bool secondary) => Math.Max(0,
            attack * (100 + stats.AttackPercent.Of(DamageCalculator.WeaponKind(player.Class, secondary))) / 100);
        return new ScPacket
        {
            Type = mainType,
            MainWeaponUpgrade = (byte)stats.MeleeUpgrade,
            MinHit = Shown(stats.MinHit, false),
            MaxHit = Shown(stats.MaxHit, false),
            HitRate = stats.HitRate,
            CriticalHitRate = (short)stats.CriticalChance,
            CriticalHitMultiplier = stats.CriticalRate,
            Type2 = secondaryType,
            SecondaryWeaponUpgrade = (short)stats.RangedUpgrade,
            SecondaryMinHit = (short)Shown(stats.MinDistance, true),
            SecondaryMaxHit = (short)Shown(stats.MaxDistance, true),
            SecondaryHitRate = (short)stats.DistanceRate,
            SecondaryCriticalHitRate = (short)stats.DistanceCriticalChance,
            SecondaryCriticalHitMultiplier = (short)stats.DistanceCriticalRate,
            ArmorUpgrade = (byte)stats.DefenceUpgrade,
            Defence = (short)Math.Max(0, stats.Defence),
            DefenceRate = (short)stats.DefenceDodge,
            DistanceDefence = (short)Math.Max(0, stats.DistanceDefence),
            DistanceDefenceRate = (short)stats.DistanceDefenceDodge,
            MagicalDefence = (short)Math.Max(0, stats.MagicDefence),
            FireResistance = (short)ElementalDamage.Resistance(stats.FireResistance, stats.FireResistancePercent),
            WaterResistance = (short)ElementalDamage.Resistance(stats.WaterResistance, stats.WaterResistancePercent),
            LightResistance = (short)ElementalDamage.Resistance(stats.LightResistance, stats.LightResistancePercent),
            DarkResistance = (short)ElementalDamage.Resistance(stats.DarkResistance, stats.DarkResistancePercent),
        };
    }
}
