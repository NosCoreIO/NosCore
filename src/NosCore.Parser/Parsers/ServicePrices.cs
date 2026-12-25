//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Interaction;
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    public static class ServicePrices
    {
        public static readonly IReadOnlyDictionary<ServicePriceType, (long Gold, short SeedsOfPower)> All =
            new Dictionary<ServicePriceType, (long Gold, short SeedsOfPower)>
            {
                [ServicePriceType.FamilyCreation] = (200000, 0),
                [ServicePriceType.Act4Ship] = (50000, 0),
                [ServicePriceType.IndividualArenaEntry] = (500, 0),
                [ServicePriceType.FamilyArenaEntry] = (1000, 0),
                [ServicePriceType.ArenaRevival] = (100, 0),
                [ServicePriceType.Revival] = (0, 10),
                [ServicePriceType.MateRevival] = (0, 5),
                [ServicePriceType.TimeSpaceGiveUp] = (0, 5),
            };
    }
}
