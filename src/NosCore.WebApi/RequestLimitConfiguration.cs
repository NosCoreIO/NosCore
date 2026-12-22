//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.ComponentModel.DataAnnotations;

namespace NosCore.WebApi
{
    // Per address. A sign-in takes three requests, and many players can share one address.
    public class RequestLimitConfiguration
    {
        [Range(1, int.MaxValue)]
        public int PerSecond { get; set; } = 50;

        [Range(1, int.MaxValue)]
        public int Burst { get; set; } = 1000;
    }
}
