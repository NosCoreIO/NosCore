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
