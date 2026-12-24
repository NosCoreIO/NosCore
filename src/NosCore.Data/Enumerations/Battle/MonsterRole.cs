//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Data.Enumerations.Battle
{
    // Monsters the server summons or recognises on its own rather than through a map or a script.
    public enum MonsterRole : byte
    {
        None = 0,
        OnyxDragon = 1,
        FactionGuardian = 2,
        LargeRainbowCrystal = 3,
        MediumRainbowCrystal = 4,
        SmallRainbowCrystal = 5,

        // The look of a player an enemy brought down in Glacernon, until they go back to their citadel.
        GlacernonSeal = 6
    }
}
