//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NosCore.GameObject.Infrastructure;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs;

public interface IScriptVerbCatalog
{
    IScriptVerbHandler<TVerb> Verb<TVerb>();

    IScriptQueryHandler<TQuery, TResult> Query<TQuery, TResult>();
}

// Finds a verb's handler by the verb's record type.
public sealed class ScriptVerbCatalog : IScriptVerbCatalog, ISingletonService
{
    private readonly FrozenDictionary<Type, IScriptVerbHandler> _handlers;

    public ScriptVerbCatalog(IEnumerable<IScriptVerbHandler> handlers)
    {
        _handlers = handlers
            .SelectMany(handler => handler.GetType().GetInterfaces()
                .Where(i => i.IsGenericType && typeof(IScriptVerbHandler).IsAssignableFrom(i))
                .Select(i => (i, handler)))
            .ToFrozenDictionary(pair => pair.i, pair => pair.handler);
    }

    public IScriptVerbHandler<TVerb> Verb<TVerb>() => (IScriptVerbHandler<TVerb>)Find(typeof(IScriptVerbHandler<TVerb>));

    public IScriptQueryHandler<TQuery, TResult> Query<TQuery, TResult>() =>
        (IScriptQueryHandler<TQuery, TResult>)Find(typeof(IScriptQueryHandler<TQuery, TResult>));

    private IScriptVerbHandler Find(Type handlerType) =>
        _handlers.TryGetValue(handlerType, out var handler)
            ? handler
            : throw new InvalidOperationException($"No handler for {handlerType.GetGenericArguments()[0].Name}.");
}
