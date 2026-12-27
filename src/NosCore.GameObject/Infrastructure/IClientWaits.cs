//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Interfaces;

namespace NosCore.GameObject.Infrastructure
{
    // The handler of a request that holds the client still until it is answered. A request that ends without an
    // answer is released.
    public interface IClientWaits<in TPacket> where TPacket : IPacket
    {
        bool LetsGo(IPacket answer);

        IPacket Release(TPacket request);
    }
}
