//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading;
using System.Threading.Tasks;
using NosCore.GameObject.Messaging.Events;

namespace NosCore.GameObject.Messaging
{
    public static class GameEventDispatcherExtensions
    {
        // Work on one map does not wait for another, so the event is left to its subject's map.
        public static void RaiseElsewhere<TEvent>(this IGameEventDispatcher gameEvents, TEvent gameEvent) where TEvent : IGameEvent
        {
            if (ExecutionContext.IsFlowSuppressed())
            {
                _ = Task.Run(() => gameEvents.RaiseAsync(gameEvent));
                return;
            }

            using (ExecutionContext.SuppressFlow())
            {
                _ = Task.Run(() => gameEvents.RaiseAsync(gameEvent));
            }
        }
    }
}
