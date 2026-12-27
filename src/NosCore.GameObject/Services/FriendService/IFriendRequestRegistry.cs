//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;

namespace NosCore.GameObject.Services.FriendService
{
    public readonly record struct FriendRequestParty(long CharacterId, long SessionId);

    public readonly record struct FriendRequest(FriendRequestParty Sender, FriendRequestParty Receiver);

    public interface IFriendRequestRegistry
    {
        IEnumerable<KeyValuePair<Guid, FriendRequest>> GetRequestsForCharacter(long characterId);
        void RegisterRequest(Guid requestId, FriendRequest request);
        bool UnregisterRequest(Guid requestId);

        // The question is gone from the screen of whoever left, so nobody can answer it any more.
        void ForgetThoseWhoLeft(IReadOnlySet<FriendRequestParty> online);
    }
}
