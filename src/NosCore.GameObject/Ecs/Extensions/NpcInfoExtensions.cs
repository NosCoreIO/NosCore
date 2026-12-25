//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Ecs.Extensions;

public static class NpcInfoExtensions
{
    public static EInfoNpcMonsterPacket GenerateNpcInfo(this INonPlayableEntity entity)
    {
        var info = entity.NpcMonster.GenerateNpcInfo();
        info.Level = entity.Level;
        info.MaxHp = entity.MaxHp;
        info.MaxMp = entity.MaxMp;
        return info;
    }

    public static EInfoNpcMonsterPacket GenerateNpcInfo(this Mate mate, Inventory inventory)
    {
        var gear = mate.GearStats(inventory);
        var isPet = mate.MateType == MateType.Pet;
        var info = mate.NpcMonster.GenerateNpcInfo();
        info.Level = mate.Level;
        info.Element = gear.Element != ElementType.Neutral ? (byte)gear.Element : info.Element;
        info.ElementRate += (short)gear.ElementRate;
        info.AttackUpgrade = (byte)(isPet ? mate.Attack : info.AttackUpgrade + gear.MainWeaponUpgrade);
        info.DamageMinimum = (short)(mate.DamageMinimum + gear.MinHit);
        info.DamageMaximum = (short)(mate.DamageMaximum + gear.MaxHit);
        info.Concentrate = (short)(mate.Concentrate + gear.HitRate);
        info.CriticalChance = (byte)(mate.CriticalChance + gear.CriticalChance);
        info.CriticalRate = (short)(mate.CriticalRate + gear.CriticalRate);
        info.DefenceUpgrade = (byte)(isPet ? mate.Defence : info.DefenceUpgrade + gear.ArmourUpgrade);
        info.CloseDefence = (short)(mate.CloseDefence + gear.CloseDefence);
        info.DefenceDodge = (short)(mate.Dodge + gear.DefenceDodge);
        info.DistanceDefence = (short)(mate.DistanceDefence + gear.DistanceDefence);
        info.DistanceDefenceDodge = (short)(mate.Dodge + gear.DistanceDefenceDodge);
        info.MagicDefence = (short)(mate.MagicDefence + gear.MagicDefence);
        info.FireResistance += (short)gear.FireResistance;
        info.WaterResistance += (short)gear.WaterResistance;
        info.LightResistance += (short)gear.LightResistance;
        info.DarkResistance += (short)gear.DarkResistance;
        info.MaxHp = mate.CurrentMaxHp;
        info.MaxMp = mate.CurrentMaxMp;
        info.Morph = mate.Morph;
        info.Name = mate.WireName();
        info.SpecialistName = mate.SpecialistName;
        return info;
    }

    public static EInfoNpcMonsterPacket GenerateNpcInfo(this NpcMonsterDto npc)
    {
        return new EInfoNpcMonsterPacket
        {
            SubType = 10,
            NpcMonsterVNum = npc.NpcMonsterVNum,
            Level = npc.Level,
            Element = npc.Element,
            AttackClass = npc.AttackClass,
            ElementRate = npc.ElementRate,
            AttackUpgrade = npc.AttackUpgrade,
            DamageMinimum = npc.DamageMinimum,
            DamageMaximum = npc.DamageMaximum,
            Concentrate = npc.Concentrate,
            CriticalChance = npc.CriticalChance,
            CriticalRate = npc.CriticalRate,
            DefenceUpgrade = npc.DefenceUpgrade,
            CloseDefence = npc.CloseDefence,
            DefenceDodge = npc.DefenceDodge,
            DistanceDefence = npc.DistanceDefence,
            DistanceDefenceDodge = npc.DistanceDefenceDodge,
            MagicDefence = npc.MagicDefence,
            FireResistance = npc.FireResistance,
            WaterResistance = npc.WaterResistance,
            LightResistance = npc.LightResistance,
            DarkResistance = npc.DarkResistance,
            MaxHp = npc.MaxHp,
            MaxMp = npc.MaxMp,
            Name = MateExtensions.NoNameGiven,
            SpecialistName = Game18NConstString.Undefined,
            Unknown = 0,
        };
    }
}
