//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NosCore.Core.Observability;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Messaging
{
    public interface IGameEventDispatcher
    {
        Task RaiseAsync<TEvent>(TEvent gameEvent) where TEvent : IGameEvent;
    }

    // Every class with a public Handle or HandleAsync taking one event handles it (see GameEventRoutes);
    // a keyed event reaches only the handlers of its keys and those without any.
    // A handler is built from the container the first time it runs and then kept, because building one can
    // mean building hundreds of services; handlers and their services hold no state of their own.
    // Handlers run one after another; one that throws is logged and the next still runs. Like a packet
    // handler, they run on the subject's map unless the raiser already holds one.
    public sealed class GameEventDispatcher(IServiceProvider services, ILogger<GameEventDispatcher> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IGameEventDispatcher
    {
        private readonly ConcurrentDictionary<object, object> _handlers = new(ReferenceEqualityComparer.Instance);

        public async Task RaiseAsync<TEvent>(TEvent gameEvent) where TEvent : IGameEvent
        {
            if (gameEvent is IPlayerEvent { PlayerHasLeft: true })
            {
                return;
            }

            var map = MapExecutor.IsInsideAny ? null : gameEvent.Subject?.MapInstance;
            if (map == null)
            {
                await HandleAsync(gameEvent);
                return;
            }

            var started = false;
            try
            {
                await map.Executor.RunHandlerAsync(() =>
                {
                    started = true;
                    return HandleAsync(gameEvent);
                });
            }
            catch (ObjectDisposedException) when (!started)
            {
                await HandleAsync(gameEvent);
            }
        }

        private async Task HandleAsync<TEvent>(TEvent gameEvent) where TEvent : IGameEvent
        {
            foreach (var handler in GameEventRoutes.For(gameEvent))
            {
                try
                {
                    var instance = _handlers.GetOrAdd(handler,
                        static (route, provider) => ((GameEventRoute<TEvent>)route).Create(provider), services);
                    await handler.Handle(instance, gameEvent);
                }
                catch (Exception ex) when (ex is not MasterUnavailableException || gameEvent is not IPlayerRequestEvent)
                {
                    NosCoreMetrics.RecordFailure(FailureBoundary.GameEvent);
                    logger.LogError(ex, logLanguage[LogLanguageKey.GAME_EVENT_HANDLER_FAILED], handler.HandlerType.Name, typeof(TEvent).Name);
                }
            }
        }

        public static IReadOnlyList<Type> HandlerTypesOf<TEvent>() where TEvent : IGameEvent =>
            GameEventRoutes.For<TEvent>().Select(h => h.HandlerType).ToList();
    }
}
