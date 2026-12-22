//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.ComponentModel.DataAnnotations;

namespace NosCore.Core.Configuration
{
    // The busiest play sends about ten packets a second. A client whose network stalled sends all it
    // held back at once, so the burst covers the five minutes after which a silent connection is closed.
    public class PacketLimitConfiguration
    {
        [Range(1, int.MaxValue)]
        public int PerSecond { get; set; } = 100;

        [Range(1, int.MaxValue)]
        public int Burst { get; set; } = 5000;
    }
}
