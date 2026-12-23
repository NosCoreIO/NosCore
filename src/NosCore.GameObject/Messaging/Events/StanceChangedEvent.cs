//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Messaging.Events
{
    // The second form of a specialist began or ended.
    public sealed record StanceChangedEvent(IAliveEntity Target) : IGameEvent
    {
        public IAliveEntity? Subject => Target;

        public IAliveEntity Target { get; init; } = Target;
    }
}
