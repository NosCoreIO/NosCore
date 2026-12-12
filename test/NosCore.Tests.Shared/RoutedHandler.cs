//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;

namespace NosCore.Tests.Shared
{
    public static class RoutedHandler
    {
        // Runs the handler only when the dispatcher would route this event to it, as a raise does.
        public static Task HandleRoutedAsync<TEvent>(this object handler, TEvent gameEvent) where TEvent : IGameEvent =>
            GameEventRoutes.For(gameEvent).FirstOrDefault(r => r.HandlerType == handler.GetType()) is { } route
                ? route.Handle(handler, gameEvent)
                : Task.CompletedTask;
    }
}
