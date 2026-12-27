//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Services.MailService;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.MailService
{
    [TestClass]
    public class MissedMailMonitorTests : MinuteSweepMonitorTests<MissedMailMonitor>
    {
        protected override void Serve(Func<Task> sweep) =>
            World.Freeze<Mock<IMailService>>().Setup(s => s.ShowMissedAsync()).Returns(sweep);
    }
}
