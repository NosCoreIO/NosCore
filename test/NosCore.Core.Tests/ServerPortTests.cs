//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Net;
using System.Net.Sockets;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Core.Hosting;

namespace NosCore.Core.Tests
{
    [TestClass]
    public class ServerPortTests
    {
        [TestMethod]
        public void APortAnotherServerHoldsIsRefusedWithTheWayOut()
        {
            using var other = new TcpListener(IPAddress.Any, 0);
            other.Start();
            var port = (ushort)((IPEndPoint)other.LocalEndpoint).Port;

            var refusal = Assert.ThrowsExactly<StartupRefusedException>(new ServerPort(port, "WORLD_PORT").EnsureFree);

            StringAssert.StartsWith(refusal.Message, $"Port {port} cannot be opened");
            StringAssert.Contains(refusal.Message, "set WORLD_PORT");
        }

        [TestMethod]
        public void AFreePortIsLeftFree()
        {
            using var other = new TcpListener(IPAddress.Any, 0);
            other.Start();
            var port = (ushort)((IPEndPoint)other.LocalEndpoint).Port;
            other.Stop();

            new ServerPort(port, "WORLD_PORT").EnsureFree();

            using var server = new TcpListener(IPAddress.Any, port);
            server.Start();
        }
    }
}
