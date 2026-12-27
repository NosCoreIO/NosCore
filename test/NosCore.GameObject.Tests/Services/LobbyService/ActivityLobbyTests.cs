//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.GameObject.Services.EngagementService;
using NosCore.GameObject.Services.LobbyService;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.LobbyService
{
    [TestClass]
    public class ActivityLobbyTests
    {
        private sealed class Activity : ILobbyActivity<string, string>
        {
            public bool Prepares { get; init; } = true;

            public string? Refuses { get; init; }

            public bool Throws { get; set; }

            public string? FailsToLaunch { get; init; }

            public TimeSpan? Every { get; init; }

            public ActivityLobby<string, string>? Lobby { get; set; }

            public List<string> Calls { get; } = [];

            public Engagement SignedUpAs => Engagement.SignedUpForMiniGame;

            public TimeSpan SignUpTime => TimeSpan.FromSeconds(30);

            public TimeSpan? MatchEvery => Every;

            public Task<bool> PrepareAsync() => Task.FromResult(Prepares);

            public Task AnnounceAsync(Game18NConstString delay, int amount)
            {
                Calls.Add($"announce {amount}");
                return Task.CompletedTask;
            }

            public Task<bool> OpenAsync(DateTimeOffset closesAt)
            {
                Calls.Add("open");
                return Task.FromResult(true);
            }

            public Task<IReadOnlyList<string>> MatchAsync(IReadOnlyCollection<string> entrants)
            {
                if (Throws)
                {
                    throw new InvalidOperationException();
                }

                if (Every != null)
                {
                    foreach (var entrant in entrants)
                    {
                        Lobby?.TryWithdraw(entrant[0] - 'a' + 1);
                    }
                }

                return Task.FromResult<IReadOnlyList<string>>(entrants.Order().ToList());
            }

            public Task<bool> LaunchAsync(string match)
            {
                Calls.Add($"launch {match}");
                if (match == FailsToLaunch)
                {
                    throw new InvalidOperationException();
                }

                return Task.FromResult(match != Refuses);
            }

            public Task ClosedAsync(IReadOnlyCollection<string> entrants)
            {
                Calls.Add(string.Join(" ", entrants.Order().Prepend("closed")));
                return Task.CompletedTask;
            }

            public void Failed(Exception exception) => Calls.Add("failed");

            public void Ended() => Calls.Add("ended");
        }

        private readonly TestClock _clock = new(Instant.FromUtc(2026, 1, 1, 12, 0));
        private readonly SignUpService _signUps = new();

        private static async Task UntilAsync(Func<bool> condition)
        {
            for (var i = 0; i < 300 && !condition(); i++)
            {
                await Task.Delay(10);
            }

            Assert.IsTrue(condition());
        }

        private async Task CloseAsync(ActivityLobby<string, string> lobby)
        {
            for (var i = 0; i < 300 && lobby.IsRunning; i++)
            {
                _clock.AdvanceSeconds(30);
                await Task.Delay(10);
            }

            Assert.IsFalse(lobby.IsRunning);
        }

        [TestMethod]
        public void NobodySignsUpBeforeTheLobbyOpens()
        {
            var lobby = new ActivityLobby<string, string>(new Activity(), _clock, _signUps);

            Assert.IsFalse(lobby.TrySignUp(1, "a"));
            Assert.AreEqual(LobbyPhase.Idle, lobby.Phase);
        }

        [TestMethod]
        public async Task EntrantsOfTheSignUpAreMatchedAndLaunchedOnceItCloses()
        {
            var activity = new Activity();
            var lobby = new ActivityLobby<string, string>(activity, _clock, _signUps);

            Assert.IsTrue(lobby.TryStart(false));
            await UntilAsync(() => lobby.IsOpen);
            Assert.IsTrue(lobby.TrySignUp(2, "b"));
            Assert.IsTrue(lobby.TrySignUp(1, "a"));
            Assert.IsFalse(lobby.TrySignUp(1, "a"));
            Assert.AreEqual(_clock.GetUtcNow() + activity.SignUpTime, lobby.ClosesAt);
            await CloseAsync(lobby);

            Assert.AreEqual("open, launch a, launch b, closed a b, ended", string.Join(", ", activity.Calls));
            Assert.AreEqual(LobbyPhase.Idle, lobby.Phase);
            Assert.IsFalse(lobby.IsSignedUp(1));
        }

        [TestMethod]
        public async Task AWithdrawnEntrantIsLeftOut()
        {
            var activity = new Activity();
            var lobby = new ActivityLobby<string, string>(activity, _clock, _signUps);
            Assert.IsTrue(lobby.TryStart(false));
            await UntilAsync(() => lobby.IsOpen);
            lobby.TrySignUp(1, "a");
            lobby.TrySignUp(2, "b");

            Assert.IsTrue(lobby.TryWithdraw(1));
            await CloseAsync(lobby);

            Assert.AreEqual("open, launch b, closed b, ended", string.Join(", ", activity.Calls));
        }

        [TestMethod]
        public async Task OnlyOneRunGoesAtATime()
        {
            var lobby = new ActivityLobby<string, string>(new Activity(), _clock, _signUps);

            Assert.IsTrue(lobby.TryStart(false));
            Assert.IsFalse(lobby.TryStart(false));
            await CloseAsync(lobby);
            Assert.IsTrue(lobby.TryStart(false));
        }

        [TestMethod]
        public async Task TheCountdownComesBeforeTheSignUp()
        {
            var activity = new Activity();
            var lobby = new ActivityLobby<string, string>(activity, _clock, _signUps);

            Assert.IsTrue(lobby.TryStart(true));
            await UntilAsync(() => activity.Calls.Count == 1);

            Assert.AreEqual(LobbyPhase.Announcing, lobby.Phase);
            Assert.IsFalse(lobby.TrySignUp(1, "a"));
            await CloseAsync(lobby);
            Assert.AreEqual("announce 5, announce 1, announce 30, announce 10, open, closed, ended", string.Join(", ", activity.Calls));
        }

        [TestMethod]
        public async Task AnActivityThatCannotRunNeverOpens()
        {
            var activity = new Activity { Prepares = false };
            var lobby = new ActivityLobby<string, string>(activity, _clock, _signUps);

            Assert.IsTrue(lobby.TryStart(true));
            await CloseAsync(lobby);

            Assert.AreEqual("closed, ended", string.Join(", ", activity.Calls));
        }

        [TestMethod]
        public async Task ARefusedLaunchLeavesTheOtherMatchesUnlaunched()
        {
            var activity = new Activity { Refuses = "a" };
            var lobby = new ActivityLobby<string, string>(activity, _clock, _signUps);
            Assert.IsTrue(lobby.TryStart(false));
            await UntilAsync(() => lobby.IsOpen);
            lobby.TrySignUp(1, "a");
            lobby.TrySignUp(2, "b");

            await CloseAsync(lobby);

            Assert.AreEqual("open, launch a, closed a b, ended", string.Join(", ", activity.Calls));
        }

        [TestMethod]
        public async Task AMatchThatFailsToLaunchDoesNotStopTheOthers()
        {
            var activity = new Activity { FailsToLaunch = "a" };
            var lobby = new ActivityLobby<string, string>(activity, _clock, _signUps);
            Assert.IsTrue(lobby.TryStart(false));
            await UntilAsync(() => lobby.IsOpen);
            lobby.TrySignUp(1, "a");
            lobby.TrySignUp(2, "b");

            await CloseAsync(lobby);

            Assert.AreEqual("open, launch a, failed, launch b, closed a b, ended", string.Join(", ", activity.Calls));
        }

        [TestMethod]
        public async Task AFailureIsReportedAndTheLobbyShuts()
        {
            var activity = new Activity { Throws = true };
            var lobby = new ActivityLobby<string, string>(activity, _clock, _signUps);
            Assert.IsTrue(lobby.TryStart(false));
            await UntilAsync(() => lobby.IsOpen);
            lobby.TrySignUp(1, "a");

            await CloseAsync(lobby);

            Assert.AreEqual("open, closed a, failed, ended", string.Join(", ", activity.Calls));
            Assert.IsFalse(lobby.IsSignedUp(1));
        }

        [TestMethod]
        public async Task ARollingLobbyGoesOnAfterARoundThatFails()
        {
            var activity = new Activity { Every = TimeSpan.FromSeconds(10), Throws = true };
            var lobby = new ActivityLobby<string, string>(activity, _clock, _signUps);
            activity.Lobby = lobby;

            Assert.IsTrue(lobby.TryStart(false));
            await UntilAsync(() => activity.Calls.Contains("failed") && _clock.ArmedTimers > 0);
            activity.Throws = false;
            Assert.IsTrue(lobby.TrySignUp(1, "a"));
            _clock.AdvanceSeconds(10);
            await UntilAsync(() => activity.Calls.Contains("launch a"));
            await CloseAsync(lobby);

            Assert.AreEqual("open, failed, launch a, closed, ended", string.Join(", ", activity.Calls));
        }

        [TestMethod]
        public async Task ARollingLobbyMatchesItsEntrantsAsTheyCome()
        {
            var activity = new Activity { Every = TimeSpan.FromSeconds(10) };
            var lobby = new ActivityLobby<string, string>(activity, _clock, _signUps);
            activity.Lobby = lobby;

            Assert.IsTrue(lobby.TryStart(false));
            await UntilAsync(() => _clock.ArmedTimers > 0);
            Assert.IsTrue(lobby.TrySignUp(1, "a"));
            _clock.AdvanceSeconds(10);
            await UntilAsync(() => activity.Calls.Contains("launch a") && _clock.ArmedTimers > 0);
            Assert.IsTrue(lobby.IsOpen);
            Assert.IsTrue(lobby.TrySignUp(2, "b"));
            _clock.AdvanceSeconds(10);
            await UntilAsync(() => activity.Calls.Contains("launch b"));
            await CloseAsync(lobby);

            Assert.AreEqual("open, launch a, launch b, closed, ended", string.Join(", ", activity.Calls));
        }
    }
}
