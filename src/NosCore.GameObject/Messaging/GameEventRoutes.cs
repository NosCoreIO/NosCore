//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.GameObject.Messaging.Events;

namespace NosCore.GameObject.Messaging
{
    public sealed record GameEventRoute<TEvent>(Type HandlerType, int Order, Func<IServiceProvider, object> Create,
        Func<object, TEvent, Task> Handle) where TEvent : IGameEvent;

    // NosCore.DiGenerator registers every handler of an assembly from a module initializer, so
    // nothing is scanned at run time. Handlers of one event run by ascending order, then by name.
    public static class GameEventRoutes
    {
        public static void Register<TEvent>(params GameEventRoute<TEvent>[] routes) where TEvent : IGameEvent =>
            Routes<TEvent>.Add(routes);

        public static IReadOnlyList<GameEventRoute<TEvent>> For<TEvent>() where TEvent : IGameEvent => Routes<TEvent>.All;

        private static class Routes<TEvent> where TEvent : IGameEvent
        {
            private static readonly object Sync = new();

            public static GameEventRoute<TEvent>[] All { get; private set; } = [];

            public static void Add(GameEventRoute<TEvent>[] routes)
            {
                lock (Sync)
                {
                    var all = new List<GameEventRoute<TEvent>>(All);
                    all.AddRange(routes);
                    all.Sort(static (a, b) => a.Order != b.Order
                        ? a.Order.CompareTo(b.Order)
                        : string.CompareOrdinal(a.HandlerType.FullName, b.HandlerType.FullName));
                    All = all.ToArray();
                }
            }
        }
    }
}
