//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Items;

namespace NosCore.Parser.Parsers
{
    // The client picks a card's upgrade material from its vnum; every card left out here takes souls.
    public static class SpecialistUpgradeMaterials
    {
        public static readonly IReadOnlyDictionary<short, SpecialistUpgradeMaterial> ByVNum = new Dictionary<short, SpecialistUpgradeMaterial>()
            .WithRange(4487, 4489, SpecialistUpgradeMaterial.DragonParts)
            .WithRange(4491, 4493, SpecialistUpgradeMaterial.DragonParts)
            .WithRange(4497, 4502, SpecialistUpgradeMaterial.DragonParts)
            .WithRange(4580, 4583, SpecialistUpgradeMaterial.HeroSouls)
            .WithRange(8521, 8524, SpecialistUpgradeMaterial.HeroSouls)
            .WithRange(8712, 8715, SpecialistUpgradeMaterial.HeroSouls)
            .WithRange(8889, 8892, SpecialistUpgradeMaterial.HeroSoulsAndShards);
    }
}
