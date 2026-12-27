//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using System.Collections.Generic;

namespace NosCore.GameObject.Services.EngagementService
{
    // Whether a player busy with something may start something else, or be taken into it. Ask again after any wait:
    // the player may have started something meanwhile.
    public interface IEngagementService
    {
        IEnumerable<Engagement> Of(PlayerComponentBundle player);

        // Null when nothing stands in the way.
        Ruling? RefusalFor(PlayerComponentBundle player, Undertaking undertaking);

        bool Allows(PlayerComponentBundle player, Undertaking undertaking) => RefusalFor(player, undertaking) == null;

        // False as well for a player who has left.
        bool Allows(ClientSession session, Undertaking undertaking) => session.PlayerIs(player => Allows(player, undertaking));
    }
}
