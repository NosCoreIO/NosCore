//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Data.Enumerations.Buff
{
    // The bad effects an armour shell resists by name, whichever card group they come from.
    public enum DebuffFamily : byte
    {
        None = 0,
        Bleeding = 1,
        Blackout = 2,
        Freeze = 3,
        HandOfDeath = 4,
        Blind = 5,
        Shock = 6
    }
}
