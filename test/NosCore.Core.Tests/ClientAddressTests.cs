//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Core.Hosting;

namespace NosCore.Core.Tests
{
    [TestClass]
    public class ClientAddressTests
    {
        [TestMethod]
        [DataRow("203.0.113.7", "203.0.113.7")]
        [DataRow("::ffff:203.0.113.7", "203.0.113.7")]
        [DataRow("2001:db8:1:2:aaaa::1", "2001:db8:1:2::/64")]
        [DataRow("2001:db8:1:2:bbbb::9", "2001:db8:1:2::/64")]
        [DataRow("2001:db8:1:3::1", "2001:db8:1:3::/64")]
        [DataRow(null, "")]
        public void ACustomersAddressesCountAsOne(string? address, string group) =>
            Assert.AreEqual(group, ClientAddress.Group(address));

        [TestMethod]
        [DataRow("127.0.0.1", true)]
        [DataRow("::1", true)]
        [DataRow("::ffff:127.0.0.1", true)]
        [DataRow("10.1.2.3", true)]
        [DataRow("172.16.0.1", true)]
        [DataRow("172.32.0.1", false)]
        [DataRow("192.168.1.20", true)]
        [DataRow("fe80::1", true)]
        [DataRow("fd00::1", true)]
        [DataRow("203.0.113.7", false)]
        [DataRow("2001:db8::1", false)]
        [DataRow(null, false)]
        public void OnlyThisComputerAndItsNetworkAreLocal(string? address, bool local) =>
            Assert.AreEqual(local, ClientAddress.IsLocal(address));
    }
}
