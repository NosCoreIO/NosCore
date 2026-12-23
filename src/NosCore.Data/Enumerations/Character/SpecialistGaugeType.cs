//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Data.Enumerations.Character
{
    // The bar the client opens for a specialist, by the number it knows it by.
    public enum SpecialistGaugeType : byte
    {
        Heat = 2,
        Gravity = 3,
        Fuel = 4,
        Sharpness = 5,
        HolyEnergy = 7,
        MineralTokens = 8,
        ExplosiveChargeTokens = 9,
        PyrosphereTokens = 10,
        SpareBatteryTokens = 11,
        AchillesSynchronisation = 12,
        AdmiralYiSynchronisation = 13,
        MerlinSynchronisation = 14,
        ThorSynchronisation = 15,
    }
}
