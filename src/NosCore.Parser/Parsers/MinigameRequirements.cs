//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Shared.Enumerations;

namespace NosCore.Parser.Parsers
{
    // What a player needs before the basic, good and great production objects let them play; Item.dat has no
    // column for it. The typewriter and the memory table have no known requirement.
    public static class MinigameRequirements
    {
        public static readonly IReadOnlyDictionary<short, (byte Level, ReputationType Reputation)> ByVNum =
            new Dictionary<short, (byte Level, ReputationType Reputation)>()
                .WithRange(3117, 3120, ((byte)30, ReputationType.GreenSoldier))
                .WithRange(3121, 3124, ((byte)40, ReputationType.GreenExpert))
                .WithRange(3125, 3128, ((byte)50, ReputationType.GreenLeader));
    }
}
