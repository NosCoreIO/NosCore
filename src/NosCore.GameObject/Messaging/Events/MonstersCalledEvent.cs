//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Messaging.Events
{
    // Raised when a monster brings others to its side, before any of them can fall.
    public sealed record MonstersCalledEvent(IAliveEntity Caller, int Count) : IGameEvent
    {
        public IAliveEntity? Subject => Caller;
    }
}
