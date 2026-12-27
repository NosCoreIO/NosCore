//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Interfaces;

namespace NosCore.GameObject.Infrastructure
{
    // Watches who is told what while a request is handled, so that none ends in silence unnoticed.
    public sealed class RequestInProgress
    {
        private static readonly AsyncLocal<RequestInProgress?> Current = new();

        // A request the server makes in the middle of another one answers both.
        private readonly RequestInProgress? _outer = Current.Value;

        private readonly ClientSession _sender;

        private readonly Func<IPacket, bool> _letsGo;

        private volatile bool _isAnswered;

        private volatile bool _isLetGo;

        private RequestInProgress(ClientSession sender, Func<IPacket, bool> letsGo)
        {
            _sender = sender;
            _letsGo = letsGo;
        }

        public static async Task HandleAsync<TPacket>(PacketHandler<TPacket> handler, TPacket packet, ClientSession sender)
            where TPacket : IPacket
        {
            var waits = handler as IClientWaits<TPacket>;
            var request = new RequestInProgress(sender, answer => waits?.LetsGo(answer) != false);
            Current.Value = request;
            try
            {
                await handler.ExecuteAsync(packet, sender);
            }
            finally
            {
                if (waits != null && !request._isLetGo)
                {
                    await sender.SendPacketAsync(waits.Release(packet));
                }
            }

            if (!request._isAnswered && handler.OwesAnAnswer)
            {
                sender.ReportUnanswered(packet);
            }
        }

        // The answer comes later by another way: a message another server sends back, the end of the connection.
        // Also for a request that is rightly met with silence.
        public static void Settle()
        {
            for (var request = Current.Value; request != null; request = request._outer)
            {
                request._isAnswered = true;
            }
        }

        public static void Sent(ClientSession receiver, IReadOnlyCollection<IPacket?> packets) =>
            Sent(packets, request => ReferenceEquals(request._sender, receiver));

        // The groups a request sends to are its sender's own: their map, party, raid team or family.
        public static void SentToGroup(IReadOnlyCollection<IPacket> packets, ISessionMatcher? receivers) =>
            Sent(packets, request => receivers?.Matches(request._sender.SessionKey) != false);

        // Asking someone else something is an answer too, but only what the sender is sent lets their client go.
        private static void Sent(IReadOnlyCollection<IPacket?> packets, Func<RequestInProgress, bool> reaches)
        {
            if (packets.Count == 0)
            {
                return;
            }

            Settle();
            for (var request = Current.Value; request != null; request = request._outer)
            {
                if (!request._isLetGo && reaches(request))
                {
                    request._isLetGo = packets.OfType<IPacket>().Any(request._letsGo);
                }
            }
        }
    }
}
