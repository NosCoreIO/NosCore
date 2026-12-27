//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Data.Enumerations.Items
{
    public enum ItemType : byte
    {
        Weapon = 0,
        Armor = 1,
        Fashion = 2,
        Jewelery = 3,
        Specialist = 4,
        Box = 5,
        Shell = 6,
        Main = 10,
        Upgrade = 11,
        Production = 12,
        Map = 13,
        Special = 14,
        Potion = 15,
        Event = 16,
        Title = 17,
        Quest1 = 18,
        Sell = 20,
        Food = 21,
        Snack = 22,
        Fish = 23,
        Magical = 24,
        Part = 25,
        Teacher = 26,
        Ammo = 27,
        Quest2 = 28,
        House = 30,
        // Named the wrong way round: Garden is what stands on the terrace, Terrace what stands in the garden.
        Garden = 31,
        Minigame = 32,
        Terrace = 33,
        MinilandTheme = 34
    }
}
