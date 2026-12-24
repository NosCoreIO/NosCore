//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Messaging.Events
{
    // A loss of dignity took the player to a lower tier.
    public sealed record DignityTierLostEvent(PlayerComponentBundle Character) : IGameEvent
    {
        public IAliveEntity? Subject => Character;
    }
}
