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
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.Packets.Interfaces;

namespace NosCore.GameObject.Networking.ClientSession
{
    // What the rest of the server sends to a player who is still loading in waits here, in order, until their map
    // and lists are on screen. Only the session's own packet handling, which does the loading, is let through.
    public sealed class SessionNews
    {
        private readonly Lock _gate = new();
        private List<IPacket?> _waiting = [];
        private List<(long CharacterId, bool Connected, List<IPacket?> Packets)>? _connections;

        // A refresh may have read the previous status. Hold only this player's updates until
        // their list is sent, so a slow lookup cannot stall the channel's ordered news.
        internal Task SendConnectionAsync(ClientSession session, long characterId, bool connected, IEnumerable<IPacket?> packets)
        {
            lock (_gate)
            {
                if (_connections != null && !MustWait(session))
                {
                    _connections.Add((characterId, connected, packets.ToList()));
                    return Task.CompletedTask;
                }
            }

            return session.SendPacketsAsync(packets);
        }

        // The player's packet lock serialises the list requests and catch-up.
        internal async Task RefreshListsAsync(ClientSession session, IPubSubHub pubSubHub, Func<Task> refresh)
        {
            lock (_gate)
            {
                _connections = [];
            }

            IReadOnlySet<long>? online = null;
            var held = 0;
            try
            {
                await refresh();
                lock (_gate)
                {
                    held = _connections.Count;
                    if (held == 0)
                    {
                        _connections = null;
                        return;
                    }
                }

                // A slow notice can predate the list. Only check changes already waiting when
                // we ask the master again. Those arriving during this read may be newer.
                try
                {
                    online = await pubSubHub.GetOnlineCharacterIdsAsync();
                }
                catch (MasterUnavailableException)
                {
                    // Deliver what we have. The next successful catch-up can correct the list.
                }
            }
            finally
            {
                Task send;
                lock (_gate)
                {
                    var packets = _connections?
                        .Where((change, index) => index >= held || online == null || online.Contains(change.CharacterId) == change.Connected)
                        .SelectMany(change => change.Packets).ToList();
                    _connections = null;
                    send = packets is { Count: > 0 } ? session.SendPacketsAsync(packets) : Task.CompletedTask;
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
