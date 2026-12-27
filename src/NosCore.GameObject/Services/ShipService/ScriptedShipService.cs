//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.EngagementService;
using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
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
        IScriptedInstanceService scriptedInstanceService,
        IMapChangeService mapChangeService,
        IMapInstanceAccessorService mapInstanceAccessorService,
        IRandomProvider random,
        IClock clock,
        IEngagementService engagements,
        IPlayerRevivalService playerRevivalService) where TSailing : notnull
    {
        protected readonly ConcurrentDictionary<TSailing, ScriptedInstanceRun> Sailings = new();
        protected IMapChangeService MapChange => mapChangeService;
        protected IClock Clock => clock;
        protected IEngagementService Engagements => engagements;
        private readonly IPlayerRevivalService _playerRevivalService = playerRevivalService;
        private readonly SemaphoreSlim _sailingLock = new(1, 1);
        private readonly ConcurrentDictionary<string, IInstanceScript> _scripts = new();

        public Task DisembarkAsync(ClientSession session)
        {
            var character = session.Character;
            if (character.MapInstance is not { } ship || !Sailings.Values.Any(run => run.Rooms.Values.Contains(ship.MapInstanceId)))
            {
                return Task.CompletedTask;
            }

            return mapChangeService.ChangeMapAsync(session, character.MapId, character.MapX, character.MapY);
        }

        protected abstract string ScriptOf(TSailing sailing);

        // How long the passengers stay aboard after the script has ended.
        protected virtual TimeSpan LandingDelay => TimeSpan.FromSeconds(10);

        protected bool IsOpen(ScriptedInstanceRun run) => Deck(run) != null;

        // Where the passengers go once the run of their sailing has ended.
        protected abstract Task SailAsync(ClientSession session, EndStateType? end);

        // Puts the passenger on a free cell of the deck of the sailing's run, starting the run if needed.
        // A run without an opening time starts when its first passenger enters.
        protected async Task<bool> TakeAboardAsync(ClientSession session, TSailing sailing, Instant? openedAt)
        {
            if (await MapExecutor.StepAwayAsync(() => GetOrCreateDeckAsync(sailing, openedAt)) is not { } deck
                || !engagements.Allows(session, Undertaking.BoardShip)
                || mapInstanceAccessorService.GetMapInstance(deck) is not { } ship
                || _scripts[ScriptOf(sailing)].Definition.Deck is not { } area)
            {
                return false;
            }

            var (x, y) = FreeSpot(ship, area.X, area.Y, area.Width, area.Height);
            await mapChangeService.ChangeMapInstanceAsync(session, deck, x, y);
            return true;
        }

        protected (short X, short Y) LandingCell(MapSpotDto landing) =>
            mapInstanceAccessorService.GetBaseMapById(landing.MapId) is { } map
                ? FreeSpot(map, landing.MapX, landing.MapY, landing.Size, landing.Size)
                : (landing.MapX, landing.MapY);

        private (short X, short Y) FreeSpot(MapInstance map, short x, short y, short width, short height) =>
            map.Map.RandomWalkableCell(random, x, y, width, height) ?? (x, y);

        private async Task<Guid?> GetOrCreateDeckAsync(TSailing sailing, Instant? openedAt)
        {
            await _sailingLock.WaitAsync();
            try
            {
                if (Sailings.TryGetValue(sailing, out var existing) && Deck(existing) is { } open)
                {
                    return open;
                }

                var script = ScriptOf(sailing);
                if (!_scripts.TryGetValue(script, out var loaded))
                {
                    loaded = await scriptedInstanceService.LoadScriptAsync(script);
                    if (loaded == null)
                    {
                        return null;
                    }

                    _scripts[script] = loaded;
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

        private sealed class ShipHost(ScriptedShipService<TSailing> service, string name, IClock clock, Instant? openedAt) : IInstanceRunHost
        {
            private EndStateType? _end;

            public string Name => name;

            public TimeSpan AlreadyElapsed => openedAt is { } opened ? (clock.GetCurrentInstant() - opened).ToTimeSpan() : TimeSpan.Zero;

            public TimeSpan ReturnDelay => service.LandingDelay;

            public bool RevivesItsPlayers => false;

            public Task EndedAsync(ScriptedInstanceRun run, EndStateType state)
            {
                _end = state;
                return Task.CompletedTask;
            }

            // Whoever still lies on the deck when the ship lands wakes up at their save point.
            public Task ReturnAsync(ClientSession session) => session.Character.IsAlive
                ? service.SailAsync(session, _end)
                : service._playerRevivalService.AnswerAsync(session, RevivalType.AtSavePoint);
        }
    }
}
