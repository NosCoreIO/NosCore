//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.EngagementService;

namespace NosCore.GameObject.Services.LobbyService
{
    // The players who wait for something they signed up for. One entry per lobby, never per player.
    public interface ISignUpService
    {
        void Add(ISignUpList list);

        bool Holds(long characterId, Engagement signedUpAs);
    }

    public interface ISignUpList
    {
        Engagement SignedUpAs { get; }

        bool Holds(long characterId);
    }
}
