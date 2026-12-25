//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Messaging.Events
{
    // Something that lengthens or shortens the reach of the bearer's attacks landed, ended or changed.
    public sealed record AttackRangeChangedEvent(IAliveEntity Target) : IGameEvent
    {
        public IAliveEntity? Subject => Target;

        public IAliveEntity Target { get; init; } = Target;
    }
}
