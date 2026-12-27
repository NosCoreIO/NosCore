//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.Observability;
using NosCore.GameObject.Services.EventService;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.LobbyService
{
    // The sign-up every scheduled activity goes through: an optional countdown, a sign-up window during which
    // players enter, then matching and launching. One run of it goes at a time.
    public sealed class ActivityLobby<TEntrant, TMatch>(ILobbyActivity<TEntrant, TMatch> activity, TimeProvider time)
    {
        private readonly ConcurrentDictionary<long, (long Order, TEntrant Entrant)> _entrants = new();
        private readonly Lock _signUp = new();
        private long _signUps;
        private int _phase;
        private long _closesAt;
        private int _running;

        public LobbyPhase Phase => (LobbyPhase)Volatile.Read(ref _phase);

        public bool IsRunning => Volatile.Read(ref _running) == 1;

        public bool IsOpen => Phase == LobbyPhase.SignUp;

        public DateTimeOffset ClosesAt => new(Interlocked.Read(ref _closesAt), TimeSpan.Zero);

        // In the order they signed up.
        public IReadOnlyList<TEntrant> Entrants => _entrants.Values.OrderBy(e => e.Order).Select(e => e.Entrant).ToList();

        public bool IsSignedUp(long characterId) => _entrants.ContainsKey(characterId);

        public bool TryGet(long characterId, out TEntrant entrant)
        {
            var found = _entrants.TryGetValue(characterId, out var signedUp);
            entrant = signedUp.Entrant;
            return found;
        }

        // Held against the phase change so nobody signs up after matching has begun.
        public bool TrySignUp(long characterId, TEntrant entrant)
        {
            lock (_signUp)
            {
                return IsOpen && _entrants.TryAdd(characterId, (Interlocked.Increment(ref _signUps), entrant));
            }
        }

        public bool TryWithdraw(long characterId) => _entrants.TryRemove(characterId, out _);

        // Without a countdown the sign-up opens at once, so the first entrants are not turned away.
        public bool TryStart(bool withCountdown)
        {
            if (Interlocked.CompareExchange(ref _running, 1, 0) != 0)
            {
                return false;
            }

            _entrants.Clear();
            if (!withCountdown)
            {
                Open();
            }

            _ = Task.Run(async () =>
            {
                try
                {
                    await RunAsync(withCountdown);
                }
                catch (Exception e)
                {
                    Report(e);
                }
                finally
                {
                    Enter(LobbyPhase.Idle);
                    _entrants.Clear();
                    activity.Ended();
                    Volatile.Write(ref _running, 0);
                }
            });
            return true;
        }

        private async Task RunAsync(bool withCountdown)
        {
            try
            {
                if (!await activity.PrepareAsync())
                {
                    return;
                }

                if (withCountdown)
                {
                    Enter(LobbyPhase.Announcing);
                    await EventCountdown.RunAsync(time, activity.AnnounceAsync);
                    Open();
                }

                if (!await activity.OpenAsync(ClosesAt))
                {
                    return;
                }

                if (activity.MatchEvery is { } every)
                {
                    while (time.GetUtcNow() < ClosesAt)
                    {
                        try
                        {
                            await MatchAndLaunchAsync();
                        }
                        catch (Exception e)
                        {
                            // The next round still matches those waiting.
                            Report(e);
                        }

                        await DelayUntilAsync(Min(time.GetUtcNow() + every, ClosesAt));
                    }

                    return;
                }

                await activity.WhileOpenAsync(this, ClosesAt);
                await DelayUntilAsync(ClosesAt);
                Enter(LobbyPhase.Matching);
                await MatchAndLaunchAsync();
            }
            finally
            {
                Enter(LobbyPhase.Matching);
                await activity.ClosedAsync(Entrants);
            }
        }

        private async Task MatchAndLaunchAsync()
        {
            foreach (var match in await activity.MatchAsync(Entrants))
            {
                try
                {
                    if (!await activity.LaunchAsync(match))
                    {
                        return;
                    }
                }
                catch (Exception e)
                {
                    // The other matches still have their players waiting.
                    Report(e);
                }
            }
        }

        private void Report(Exception e)
        {
            activity.Failed(e);
            NosCoreMetrics.RecordFailure(FailureBoundary.EventRun);
        }

        public async Task DelayUntilAsync(DateTimeOffset due)
        {
            var left = due - time.GetUtcNow();
            if (left > TimeSpan.Zero)
            {
                await Task.Delay(left, time);
            }
        }

        private void Open()
        {
            Interlocked.Exchange(ref _closesAt, (time.GetUtcNow() + activity.SignUpTime).UtcTicks);
            Enter(LobbyPhase.SignUp);
        }

        private static DateTimeOffset Min(DateTimeOffset a, DateTimeOffset b) => a < b ? a : b;

        private void Enter(LobbyPhase phase)
        {
            lock (_signUp)
            {
                Volatile.Write(ref _phase, (int)phase);
            }
        }
    }
}
