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

        public static readonly IReadOnlyDictionary<short, (SpecialistGaugeType Type, short Maximum, (short Points, short Card)[] Tiers)> All =
            new Dictionary<short, (SpecialistGaugeType, short, (short, short)[])>
            {
                [8712] = (SpecialistGaugeType.MineralTokens, ThreeTokens, []),
                [8713] = (SpecialistGaugeType.ExplosiveChargeTokens, ThreeTokens, []),
                [8714] = (SpecialistGaugeType.PyrosphereTokens, ThreeTokens, []),
                [8715] = (SpecialistGaugeType.SpareBatteryTokens, ThreeTokens, []),
                [8889] = (SpecialistGaugeType.AchillesSynchronisation, ThreeTokens, [(100, 4352), (200, 4353), (300, 4354)]),
                [8890] = (SpecialistGaugeType.AdmiralYiSynchronisation, ThreeTokens, [(100, 4355), (200, 4356), (300, 4357)]),
                [8891] = (SpecialistGaugeType.MerlinSynchronisation, ThreeTokens, [(100, 4358), (200, 4359), (300, 4360)]),
                [8892] = (SpecialistGaugeType.ThorSynchronisation, ThreeTokens, [(100, 4361), (200, 4362), (300, 4363)]),
            };
    }
}
