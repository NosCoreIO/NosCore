//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.GroupService;

public interface IReturnPointShareService
{
    bool HasReturnPoint(PlayerComponentBundle sharer);

    // Records an offer to every other member online and returns them.
    IReadOnlyList<PlayerComponentBundle> Offer(PlayerComponentBundle sharer);

    bool TakeOffer(PlayerComponentBundle sharer, long memberId);

    // Copies the sharer's point of return onto the member; false when the sharer has none here.
    bool Accept(PlayerComponentBundle member, PlayerComponentBundle sharer);
}
