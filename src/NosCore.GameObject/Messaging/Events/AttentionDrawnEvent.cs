//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Messaging.Events
{
    // A card its bearer holds draws the enemies nearby to them.
    public sealed record AttentionDrawnEvent(IAliveEntity Bearer) : IGameEvent
    {
        public IAliveEntity? Subject => Bearer;
    }
}
