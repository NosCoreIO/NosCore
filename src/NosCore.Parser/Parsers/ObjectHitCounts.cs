//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // Landed hits that kill a monster whose data flags a fixed share per hit (ETC c3) without saying how big it is.
    // Every other flagged monster is missing here because its share is not known.
    public static class ObjectHitCounts
    {
        private const short ChickenKing = 388;
        private const short AbominableRudolph = 1427;
        private const short BrokenSeal = 2555;
        private const short GuardianStone = 2556;

        public static readonly IReadOnlyDictionary<short, int> All = new Dictionary<short, int>
        {
            // 4995 to 5019 give the same damage.
            [ChickenKing] = 5000,
            [AbominableRudolph] = 48,
            [BrokenSeal] = 30,
            [GuardianStone] = 50,
        };
    }
}
