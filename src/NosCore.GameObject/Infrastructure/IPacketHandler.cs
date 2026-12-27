//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Interfaces;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Infrastructure
{
    public interface IPacketHandler
    {
        Task ExecuteAsync(IPacket packet, ClientSession clientSession);

        // Supplied by PacketHandler<TPacket>; walking BaseType.GenericTypeArguments instead
        // silently skipped handlers whose inheritance chain did not match.
        Type PacketType { get; }
    }

    public interface ILoginPacketHandler
    {
    }

    public interface IWorldPacketHandler
    {
    }

    public interface IPacketHandler<in TPacket> : IPacketHandler where TPacket : IPacket
    {
        Task ExecuteAsync(TPacket packet, ClientSession clientSession);
    }

    public abstract class PacketHandler<TPacket> : IPacketHandler<TPacket> where TPacket : IPacket
    {
        public Type PacketType => typeof(TPacket);

        // A handler whose client shows the change by itself, or waits for nothing, says so here. Any other request that
        // ends without a word to anyone is reported, and fails the end-to-end scenario that sent it.
        public virtual bool OwesAnAnswer => true;

        public abstract Task ExecuteAsync(TPacket packet, ClientSession clientSession);

        public Task ExecuteAsync(IPacket packet, ClientSession clientSession)
        {
            return RequestInProgress.HandleAsync(this, (TPacket)packet, clientSession);
        }
    }
}
