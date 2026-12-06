//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // The ammunition box each kind of weapon reloads from, by weapon subtype and the classes that wear it.
    // Item.dat names no box.
    public static class WeaponAmmunition
    {
        private const byte CatapultOrCrossbow = 5;
        private const byte Bow = 6;
        private const byte Adventurer = 1;
        private const byte Swordsman = 2;
        private const byte Archer = 4;

        public static readonly IReadOnlyDictionary<(byte SubType, byte Classes), short> ByWeapon =
            new Dictionary<(byte, byte), short>
            {
                [(CatapultOrCrossbow, Adventurer)] = 2081,
                [(CatapultOrCrossbow, Swordsman)] = 2082,
                [(Bow, Archer)] = 2083,
            };
    }
}
