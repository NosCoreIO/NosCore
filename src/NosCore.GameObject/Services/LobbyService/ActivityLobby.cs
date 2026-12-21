//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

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
        private readonly EventRunGuard _run = new();
        private readonly ConcurrentDictionary<long, TEntrant> _entrants = new();
        private readonly Lock _signUp = new();
        private int _phase;
        private long _closesAt;

        public LobbyPhase Phase => (LobbyPhase)Volatile.Read(ref _phase);

        public bool IsRunning => _run.IsRunning;

        public bool IsOpen => Phase == LobbyPhase.SignUp;

        public DateTimeOffset ClosesAt => new(Interlocked.Read(ref _closesAt), TimeSpan.Zero);

        public IReadOnlyCollection<TEntrant> Entrants => _entrants.Values.ToList();

        public bool IsSignedUp(long characterId) => _entrants.ContainsKey(characterId);

        // Held against the phase change so nobody signs up after matching has begun.
        public bool TrySignUp(long characterId, TEntrant entrant)
        {
            lock (_signUp)
            {
                return IsOpen && _entrants.TryAdd(characterId, entrant);
            }
        }

        public bool TryWithdraw(long characterId) => _entrants.TryRemove(characterId, out _);

        public bool TryStart(bool withCountdown) => _run.TryStart(() => RunAsync(withCountdown), activity.Failed, () =>
        {
            Enter(LobbyPhase.Idle);
            _entrants.Clear();
            activity.Ended();
        });

        private async Task RunAsync(bool withCountdown)
        {
            if (!await activity.PrepareAsync())
            {
                return;
            }

            if (withCountdown)
            {
                Enter(LobbyPhase.Announcing);
                await EventCountdown.RunAsync(time, activity.AnnounceAsync);
            }

            _entrants.Clear();
            var closesAt = time.GetUtcNow() + activity.SignUpTime;
            Interlocked.Exchange(ref _closesAt, closesAt.UtcTicks);
            Enter(LobbyPhase.SignUp);
            if (!await activity.OpenAsync(closesAt))
            {
                return;
            }

            await activity.WhileOpenAsync(this, closesAt);
            await DelayUntilAsync(closesAt);
            Enter(LobbyPhase.Matching);
            foreach (var match in await activity.MatchAsync(Entrants))
            {
                if (!await activity.LaunchAsync(match))
                {
                    return;
                }
            }
        }

        public async Task DelayUntilAsync(DateTimeOffset due)
        {
            var left = due - time.GetUtcNow();
            if (left > TimeSpan.Zero)
            {
                await Task.Delay(left, time);
            }
        }

        private void Enter(LobbyPhase phase)
        {
            lock (_signUp)
            {
                Volatile.Write(ref _phase, (int)phase);
            }
        }
    }
}
