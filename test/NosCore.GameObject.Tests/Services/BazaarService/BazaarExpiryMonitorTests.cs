//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Services.BazaarService;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.BazaarService
{
    [TestClass]
    public class BazaarExpiryMonitorTests : MinuteSweepMonitorTests<BazaarExpiryMonitor>
    {
        protected override void Serve(Func<Task> sweep) =>
            World.Freeze<Mock<IBazaarService>>().Setup(s => s.DeleteUncollectedAsync()).Returns(async () =>
            {
                await sweep();
                return 0;
            });
    }
}
