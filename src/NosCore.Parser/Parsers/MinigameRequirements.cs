//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Shared.Enumerations;

namespace NosCore.Parser.Parsers
{
    // What a player needs before a minigame object lets them play; Item.dat has no column for it.
    public static class MinigameRequirements
    {
        public static readonly IReadOnlyDictionary<short, (byte Level, ReputationType Reputation)> ByVNum =
            new Dictionary<short, (byte Level, ReputationType Reputation)>()
                .WithRange(3117, 3120, ((byte)30, ReputationType.GreenSoldier))
                .WithRange(3121, 3124, ((byte)40, ReputationType.GreenExpert))
                .WithRange(3125, 3128, ((byte)50, ReputationType.GreenLeader))
                .WithRange(3130, 3131, ((byte)30, ReputationType.GreenSoldier));
    }
}
