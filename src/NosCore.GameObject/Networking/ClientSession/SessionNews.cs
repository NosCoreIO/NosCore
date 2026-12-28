//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NosCore.Packets.Interfaces;

namespace NosCore.GameObject.Networking.ClientSession
{
    // What the rest of the server sends to a player who is still loading in waits here, in order, until their map
    // and lists are on screen. Only the session's own packet handling, which does the loading, is let through.
    public sealed class SessionNews
    {
        private readonly Lock _gate = new();
        private List<IPacket?> _waiting = [];
        private List<IPacket?>? _connections;

        // A refresh may have read the previous status. Hold only this player's updates until
        // their list is sent, so a slow lookup cannot stall the channel's ordered news.
        internal Task SendConnectionAsync(ClientSession session, IEnumerable<IPacket?> packets)
        {
            lock (_gate)
            {
                if (_connections != null && !MustWait(session))
                {
                    _connections.AddRange(packets);
                    return Task.CompletedTask;
                }
            }

            return session.SendPacketsAsync(packets);
        }

        // The player's packet lock serialises the list requests and catch-up.
        internal async Task RefreshListsAsync(ClientSession session, Func<Task> refresh)
        {
            lock (_gate)
            {
                _connections = [];
            }

            try
            {
                await refresh();
            }
            finally
            {
                Task send;
                lock (_gate)
                {
                    var updates = _connections;
                    _connections = null;
                    send = updates is { Count: > 0 } ? session.SendPacketsAsync(updates) : Task.CompletedTask;
                }

                await send;
            }
        }

        private static bool MustWait(ClientSession session) => session.Life.State switch
        {
            SessionState.LoadingCharacter or SessionState.Arriving or SessionState.ReceivingLists => !session.PacketLock.IsHeld,
            SessionState.EnteringGame => true,
            _ => false
        };

        // False when the packets can go out now.
        public bool TryHold(ClientSession session, IEnumerable<IPacket?> packets)
        {
            if (!MustWait(session))
            {
                return false;
            }

            lock (_gate)
            {
                if (!MustWait(session))
                {
                    return false;
                }

                _waiting.AddRange(packets);
                return true;
            }
        }

        // Sends what has waited and ends the entry, with nothing able to slip in between.
        public async Task ReleaseAsync(ClientSession session, Func<IReadOnlyList<IPacket?>, Task> send)
        {
            while (session.Life.State == SessionState.ReceivingLists)
            {
                List<IPacket?> waited;
                lock (_gate)
                {
                    if (_waiting.Count == 0)
                    {
                        session.Life.TryFire(SessionTrigger.Arrive);
                        return;
                    }

                    (waited, _waiting) = (_waiting, []);
                }

                await send(waited);
            }
        }
    }
}
