//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ShipService
{
    // A ship whose decks are runs of one script, one run per sailing; what happens aboard is the
    // script, and where the passengers go once it ends is the ship's own.
    public abstract class ScriptedShipService<TSailing>(
        string script,
        IScriptedInstanceService scriptedInstanceService,
        IMapChangeService mapChangeService,
        IMapInstanceAccessorService mapInstanceAccessorService,
        IRandomProvider random,
        IClock clock) where TSailing : notnull
    {
        protected readonly ConcurrentDictionary<TSailing, ScriptedInstanceRun> Sailings = new();
        protected IMapChangeService MapChange => mapChangeService;
        protected IMapInstanceAccessorService MapInstances => mapInstanceAccessorService;
        protected IClock Clock => clock;
        private readonly SemaphoreSlim _sailingLock = new(1, 1);
        private IInstanceScript? _script;

        public Task DisembarkAsync(ClientSession session)
        {
            var character = session.Character;
            if (character.MapInstance is not { } ship || !Sailings.Values.Any(run => run.Rooms.Values.Contains(ship.MapInstanceId)))
            {
                return Task.CompletedTask;
            }

            return mapChangeService.ChangeMapAsync(session, character.MapId, character.MapX, character.MapY);
        }

        // Where the passengers go once the run of their sailing has ended.
        protected abstract Task SailAsync(ClientSession session, EndStateType? end);

        // Puts the passenger on a free cell of the deck area of the sailing's run, starting the run if needed.
        protected async Task<bool> BoardAsync(ClientSession session, TSailing sailing, Instant openedAt,
            (short X, short Y, short Width, short Height) deckArea)
        {
            if (await GetOrCreateDeckAsync(sailing, openedAt) is not { } deck
                || mapInstanceAccessorService.GetMapInstance(deck) is not { } ship)
            {
                return false;
            }

            var (x, y) = FreeSpot(ship, deckArea);
            await mapChangeService.ChangeMapInstanceAsync(session, deck, x, y);
            return true;
        }

        protected (short X, short Y) FreeSpot(MapInstance map, (short X, short Y, short Width, short Height) area) =>
            map.Map.RandomWalkableCell(random, area.X, area.Y, area.Width, area.Height) ?? (area.X, area.Y);

        private async Task<Guid?> GetOrCreateDeckAsync(TSailing sailing, Instant openedAt)
        {
            await _sailingLock.WaitAsync();
            try
            {
                if (Sailings.TryGetValue(sailing, out var existing) && Deck(existing) is { } open)
                {
                    return open;
                }

                _script ??= await scriptedInstanceService.LoadScriptAsync(script);
                if (_script is not { } loaded)
                {
                    return null;
                }

                var run = await scriptedInstanceService.InstantiateAsync(loaded, MapInstanceType.NormalInstance,
                    new ShipHost(this, script, clock, openedAt));
                if (run == null)
                {
                    return null;
                }

                Sailings[sailing] = run;
                return Deck(run);
            }
            finally
            {
                _sailingLock.Release();
            }
        }

        private Guid? Deck(ScriptedInstanceRun run)
        {
            var room = run.Rooms.Values.First();
            return run.EndState == null && scriptedInstanceService.GetRun(room) == run ? room : null;
        }

        private sealed class ShipHost(ScriptedShipService<TSailing> service, string name, IClock clock, Instant openedAt) : IInstanceRunHost
        {
            private EndStateType? _end;

            public string Name => name;

            public TimeSpan AlreadyElapsed => (clock.GetCurrentInstant() - openedAt).ToTimeSpan();

            public Task EndedAsync(ScriptedInstanceRun run, EndStateType state)
            {
                _end = state;
                return Task.CompletedTask;
            }

            public Task ReturnAsync(ClientSession session) => service.SailAsync(session, _end);
        }
    }
}
