//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Character;
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // The bar each specialist card fills, and the card each step of it gives.
    public static class SpecialistGauges
    {
        private const short ThreeTokens = 300;

        public readonly record struct GaugeTier(short Points, short Card, SpecialistGaugeSide Side = SpecialistGaugeSide.First);

        public static readonly IReadOnlyDictionary<short, (SpecialistGaugeType Type, short Maximum, GaugeTier[] Tiers)> All =
            new Dictionary<short, (SpecialistGaugeType, short, GaugeTier[])>
            {
                [906] = (SpecialistGaugeType.HolyEnergy, 100, [new(20, 4022), new(51, 4023), new(81, 4024)]),
                [8521] = (SpecialistGaugeType.Sharpness, 300, [new(61, 1460), new(180, 1461), new(300, 1462)]),
                [8522] = (SpecialistGaugeType.Heat, 100, [new(20, 1463), new(40, 1464), new(70, 1465), new(100, 1466)]),
                [8523] = (SpecialistGaugeType.Gravity, 100,
                [
                    new(30, 1467), new(90, 4004),
                    new(30, 1468, SpecialistGaugeSide.Second), new(90, 4005, SpecialistGaugeSide.Second),
                    new(30, 1469, SpecialistGaugeSide.Balanced),
                ]),
                [8524] = (SpecialistGaugeType.Fuel, 100, []),
                [8712] = (SpecialistGaugeType.MineralTokens, ThreeTokens, []),
                [8713] = (SpecialistGaugeType.ExplosiveChargeTokens, ThreeTokens, []),
                [8714] = (SpecialistGaugeType.PyrosphereTokens, ThreeTokens, []),
                [8715] = (SpecialistGaugeType.SpareBatteryTokens, ThreeTokens, []),
                [8889] = (SpecialistGaugeType.AchillesSynchronisation, ThreeTokens, [new(100, 4352), new(200, 4353), new(300, 4354)]),
                [8890] = (SpecialistGaugeType.AdmiralYiSynchronisation, ThreeTokens, [new(100, 4355), new(200, 4356), new(300, 4357)]),
                [8891] = (SpecialistGaugeType.MerlinSynchronisation, ThreeTokens, [new(100, 4358), new(200, 4359), new(300, 4360)]),
                [8892] = (SpecialistGaugeType.ThorSynchronisation, ThreeTokens, [new(100, 4361), new(200, 4362), new(300, 4363)]),
            };
    }
}
