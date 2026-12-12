//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Messaging.Events;

namespace NosCore.GameObject.Messaging
{
    // Keys empty: the handler runs for every event of its type.
    public sealed record GameEventRoute<TEvent>(Type HandlerType, int Order, GameEventKey[] Keys,
        Func<IServiceProvider, object> Create, Func<object, TEvent, Task> Handle) where TEvent : IGameEvent;

    // NosCore.DiGenerator registers every handler of an assembly from a module initializer, so
    // nothing is scanned at run time. Handlers of one event run by ascending order, then by name.
    public static class GameEventRoutes
    {
        public static void Register<TEvent>(params GameEventRoute<TEvent>[] routes) where TEvent : IGameEvent =>
            Routes<TEvent>.Add(routes);

        public static IReadOnlyList<GameEventRoute<TEvent>> For<TEvent>() where TEvent : IGameEvent => Routes<TEvent>.Current.All;

        public static IReadOnlyList<GameEventRoute<TEvent>> For<TEvent>(TEvent gameEvent) where TEvent : IGameEvent
        {
            var table = Routes<TEvent>.Current;
            if (gameEvent is not IKeyedGameEvent keyed || table.Keyed.Count == 0)
            {
                return table.All;
            }

            var picked = new List<int>(table.Unkeyed);
            foreach (var key in keyed.RouteKeys)
            {
                if (table.Keyed.TryGetValue(key, out var indexes))
                {
                    picked.AddRange(indexes);
                }
            }

            picked.Sort();
            var routes = new List<GameEventRoute<TEvent>>(picked.Count);
            for (var i = 0; i < picked.Count; i++)
            {
                if (i == 0 || picked[i] != picked[i - 1])
                {
                    routes.Add(table.All[picked[i]]);
                }
            }

            return routes;
        }

        private sealed record Table<TEvent>(GameEventRoute<TEvent>[] All, int[] Unkeyed,
            FrozenDictionary<GameEventKey, int[]> Keyed) where TEvent : IGameEvent;

        private static class Routes<TEvent> where TEvent : IGameEvent
        {
            private static readonly object Sync = new();

            public static Table<TEvent> Current { get; private set; } = new([], [], FrozenDictionary<GameEventKey, int[]>.Empty);

            public static void Add(GameEventRoute<TEvent>[] routes)
            {
                lock (Sync)
                {
                    var all = new List<GameEventRoute<TEvent>>(Current.All);
                    all.AddRange(routes);
                    all.Sort(static (a, b) => a.Order != b.Order
                        ? a.Order.CompareTo(b.Order)
                        : string.CompareOrdinal(a.HandlerType.FullName, b.HandlerType.FullName));
                    var unkeyed = Enumerable.Range(0, all.Count).Where(i => all[i].Keys.Length == 0).ToArray();
                    var keyed = Enumerable.Range(0, all.Count)
                        .SelectMany(i => all[i].Keys.Select(key => (key, i)))
                        .GroupBy(pair => pair.key, pair => pair.i)
                        .ToFrozenDictionary(g => g.Key, g => g.Distinct().Order().ToArray());
                    Current = new Table<TEvent>(all.ToArray(), unkeyed, keyed);
                }
            }
        }
    }
}
