//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.FriendService
{
    public class FriendRequestRegistry : IFriendRequestRegistry
    {
        private readonly ConcurrentDictionary<Guid, FriendRequest> _friendRequests = new();

        public IEnumerable<KeyValuePair<Guid, FriendRequest>> GetRequestsForCharacter(long characterId) =>
            _friendRequests.Where(s => s.Value.Receiver.CharacterId == characterId || s.Value.Sender.CharacterId == characterId);

        public void RegisterRequest(Guid requestId, FriendRequest request) =>
            _friendRequests[requestId] = request;

        public bool UnregisterRequest(Guid requestId) =>
            _friendRequests.TryRemove(requestId, out _);

        public void ForgetThoseWhoLeft(IReadOnlySet<FriendRequestParty> online)
        {
            foreach (var request in _friendRequests.Where(s => !online.Contains(s.Value.Sender) || !online.Contains(s.Value.Receiver)))
            {
                _friendRequests.TryRemove(request);
            }
        }
    }
}
