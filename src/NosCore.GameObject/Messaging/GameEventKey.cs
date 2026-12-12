//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using NosCore.GameObject.Messaging.Events;

namespace NosCore.GameObject.Messaging
{
    // Kind is the key attribute a handler carries, Value the enum value it names.
    public readonly record struct GameEventKey(Type Kind, long Value);

    // An event that reaches only the handlers whose key attributes match one of its keys, plus the
    // handlers that carry none.
    public interface IKeyedGameEvent : IGameEvent
    {
        IEnumerable<GameEventKey> RouteKeys { get; }
    }

    // A handler carrying a key attribute of its event runs only when the event has that key.
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public abstract class GameEventKeyAttribute<TEvent> : Attribute where TEvent : IKeyedGameEvent;
}
