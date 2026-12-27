//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using NosCore.Data.Dto;
using System.Collections.Generic;

namespace NosCore.Database.Entities
{
    public class WearableInstance : ItemInstance
    {
        public byte? Ammo { get; set; }

        public byte? Cellon { get; set; }

        public short? CloseDefence { get; set; }

        public short? Concentrate { get; set; }

        public short? CriticalDodge { get; set; }

        public byte? CriticalLuckRate { get; set; }

        public short? CriticalRate { get; set; }

        public short? DamageMaximum { get; set; }

        public short? DamageMinimum { get; set; }

        public byte? DarkElement { get; set; }

        public short? DarkResistance { get; set; }

        public short? DefenceDodge { get; set; }

        public short? DistanceDefence { get; set; }

        public short? DistanceDefenceDodge { get; set; }

        public short? ElementRate { get; set; }

        public byte? FireElement { get; set; }

        public short? FireResistance { get; set; }

        public short? HitRate { get; set; }

        // What a bead or a holder keeps inside, or the gear a partner's weapon or armour was made from.
        public short? HoldingVNum { get; set; }

        public short? Hp { get; set; }

        public bool? IsEmpty { get; set; }

        public bool? IsFixed { get; set; }

        public byte? LightElement { get; set; }

        public short? LightResistance { get; set; }

        public short? MagicDefence { get; set; }

        public short? MaxElementRate { get; set; }

        // The costume whose look a fused costume wears.
        public short? AppearanceVNum { get; set; }

        public short PityGauge { get; set; }

        // A fairy whose last upgrade failed so badly that it needs a Golden Tool before the next.
        public bool IsOvercharged { get; set; }

        // A fairy taken back a level since it was last upgraded.
        public bool IsRestored { get; set; }

        public List<CarvedRune>? Runes { get; set; }

        // Gear a failed carving damaged: its runes do nothing until a Repair Rune Anvil mends it.
        public bool IsRuneDamaged { get; set; }

        // Gear whose last carved rune a Rune Solvent lowered since it was last carved.
        public bool IsRuneDissolved { get; set; }

        // The type of the shell option each shell upgrade raised, oldest first: as many as the shell's level.
        public List<short>? ShellUpgrades { get; set; }

        // Gear whose last shell upgrade a Shell Upgrade Solvent took back since it was last upgraded.
        public bool IsShellDissolved { get; set; }

        public short? Mp { get; set; }

        // The level of the shell put on this gear, which its option values were rolled for.
        public byte? AppliedShellLevel { get; set; }

        public byte? ShellRarity { get; set; }

        public byte? WaterElement { get; set; }

        public short? WaterResistance { get; set; }

        public long? Xp { get; set; }
    }
}
