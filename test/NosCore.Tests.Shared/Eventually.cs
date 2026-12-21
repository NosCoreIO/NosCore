//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Threading.Tasks;

namespace NosCore.Tests.Shared
{
    public static class Eventually
    {
        // For work a service hands to a background task: polls every 10 ms and fails if the condition never holds.
        public static async Task TrueAsync(Func<bool> condition, int tries = 300)
        {
            for (var i = 0; i < tries && !condition(); i++)
            {
                await Task.Delay(10);
            }

            Assert.IsTrue(condition());
        }
    }
}
