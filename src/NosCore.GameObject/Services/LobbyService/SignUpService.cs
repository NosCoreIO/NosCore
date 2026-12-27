//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.EngagementService;
using System.Collections.Concurrent;
using System.Linq;

namespace NosCore.GameObject.Services.LobbyService
{
    public sealed class SignUpService : ISignUpService, ISingletonService
    {
        private readonly ConcurrentQueue<ISignUpList> _lists = new();

        public void Add(ISignUpList list) => _lists.Enqueue(list);

        public bool Holds(long characterId, Engagement signedUpAs) =>
            _lists.Any(list => list.SignedUpAs == signedUpAs && list.Holds(characterId));
    }
}
