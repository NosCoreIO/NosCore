//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Net;
using System.Net.Sockets;

namespace NosCore.Core.Hosting
{
    // The port a server listens on and the environment variable that moves it.
    public sealed record ServerPort(ushort Number, string Variable)
    {
        // Checked before the server says anything to the master: a second server on the same port would take the
        // first one's place there and end its players' sessions, without ever being able to listen.
        public void EnsureFree()
        {
            using var listener = new TcpListener(IPAddress.Any, Number);
            try
            {
                listener.Start();
            }
            catch (SocketException e)
            {
                throw new StartupRefusedException(
                    $"Port {Number} cannot be opened ({e.Message}). If this server or another program already uses it, " +
                    $"stop that one, or set {Variable} to start this server on another port.", e);
            }
        }
    }
}
