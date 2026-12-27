//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Instances.Abstractions;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Instance;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.UI;
using NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Clock;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    // The run clock, the start confirmation and the clocks of single rooms.
    public partial class ScriptedInstanceRun
    {
        private Duration _clockLimit;

        // Loser Mode runs on a longer clock, and the time a script adds or takes scales with it.
        public int ClockScale { get; set; } = 1;

        public bool IsLoserMode { get; set; }

        private const int LoserModeClockScale = 2;

        private const int LoserModeMonsterDamagePercent = 70;

        internal void TurnOnLoserMode()
        {
            IsLoserMode = true;
            ClockScale = LoserModeClockScale;
            foreach (var room in _rooms.Values)
            {
                room.MonsterDamagePercent = LoserModeMonsterDamagePercent;
            }
        }

        public void StartClock(TimeSpan limit) => Do(new StartClockVerb(limit));

        internal Instant Now => _clock.GetCurrentInstant();

        internal Duration ClockLimit
        {
            get => _clockLimit;
            set => _clockLimit = value;
        }

        internal Instant? ClockEndsAt
        {
            get => _clockEndsAt;
            set => _clockEndsAt = value;
        }

        internal Instant? ClockPausedAt
        {
            get => _clockPausedAt;
            set => _clockPausedAt = value;
        }

        internal Dictionary<int, RoomClock> RoomClocks => _roomClocks;

        internal Dictionary<int, int> RoomClockStarts { get; } = [];

        // Until the start is confirmed, the way out of the first room asks the player who opened the run
        // whether to start, and the clock waits. A player who joined them is told they cannot move yet
        // and stays. Every yes from the first room lets its player through; only the first starts the clock.
        public async Task<bool> AskToStartAsync(ClientSession session)
        {
            // A started run never asks again, so its doors do not wait for its turn.
            if (!AwaitsStart)
            {
                return false;
            }

            // Stays true when the packet could not wait for its turn: the question still comes, and nobody walks past it.
            var asked = true;
            await RunAsync(() =>
            {
                if (!AwaitsStart || IsOver || !session.HasPlayerEntity
                    || RoomOf(session.Character.MapInstance.MapInstanceId) is not { } room || room != FirstRoom)
                {
                    asked = false;
                    return Task.CompletedTask;
                }

                if (!MayStart(session))
                {
                    var player = session.Character;
                    _pending.Add(() => session.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, Game18NConstString.CannotMoveBeforeStart)));
                    return Task.CompletedTask;
                }

                _pending.Add(() => session.SendPacketAsync(new DlgiPacket
                {
                    YesPacket = new RStartPacket { Type = RStartPacketType.TimeSpaceInstanceEntry },
                    NoPacket = new RStartPacket { IsWrittenWithoutHash = true },
                    Question = Game18NConstString.WantEnterFirstRoom
                }));
                return Task.CompletedTask;
            });
            return asked;
        }

        // True when the caller is to let the player through. A yes that could not wait for its turn answers false,
        // and the run lets its player through itself once it has started.
        public async Task<bool> ConfirmStartAsync(ClientSession session, Func<Task> letThrough)
        {
            var confirmed = false;
            await RunAsync(() =>
            {
                confirmed = Confirm(session);
                return Task.CompletedTask;
            }, () =>
            {
                if (Confirm(session))
                {
                    _pending.Add(letThrough);
                }

                return Task.CompletedTask;
            });
            return confirmed;
        }

        private bool Confirm(ClientSession session)
        {
            if (!_host.AsksToStart || IsOver || !session.HasPlayerEntity
                || RoomOf(session.Character.MapInstance.MapInstanceId) is not { } room || room != FirstRoom
                || (AwaitsStart && !MayStart(session)))
            {
                return false;
            }

            var starts = _life.TryFire(RunTrigger.Confirm);
            if (starts)
            {
                CountStarters();
            }

            if (starts && _clockPausedAt is { } heldSince && _clockEndsAt is { } endsAt)
            {
                var now = _clock.GetCurrentInstant();
                _clockEndsAt = endsAt.Plus(now - heldSince);
                _clockPausedAt = _openDialogs.Count > 0 ? now : null;
                BroadcastClock();
                if (HeldForTalk)
                {
                    FreezeClock();
                }
            }

            if (_host.DrawsRoomMap && _script.Definition.Rooms.FirstOrDefault(r => r.Key == room) is { } first)
            {
                var cell = GenerateRoom(first, IsUncleared(room));
                _pending.Add(() => session.SendPacketAsync(cell));
            }

            return true;
        }

        // The player who opened the run starts it; once they have left it, whoever is still there may.
        private bool MayStart(ClientSession session) =>
            !session.PlayerIs(IsVisitedBy) && (_opener is not { } opener || opener == session.Character.CharacterId
                || !Players().WherePlayer(p => p.CharacterId == opener).Any());

        public void AddClockTime(TimeSpan extra) => Do(new AddClockTimeVerb(extra));

        // Official runs hold the clock while a talk is open, but one left open past about 30 s let it run on.
        private static readonly Duration TalkPauseLimit = Duration.FromSeconds(30);

        internal void PauseClock()
        {
            if (_clockEndsAt == null || _clockPausedAt != null || IsOver)
            {
                return;
            }

            _clockPausedAt = _clock.GetCurrentInstant();
            BroadcastClock();
            FreezeClock();
        }

        // The client keeps counting a clock down on its own unless told to stand still, and a clock it
        // is sent starts it again, so a paused clock is held still every tick.
        internal void FreezeClock() => _pending.Add(() => BroadcastAsync(Hold));

        private static GuriPacket Hold => new() { Type = GuriPacketType.FreezeTimer, Argument = 8 };

        internal bool HeldForTalk => _clockPausedAt != null && _openDialogs.Count > 0;

        private void ResumeClock()
        {
            if (AwaitsStart)
            {
                return;
            }

            if (_clockPausedAt is not { } pausedAt || _clockEndsAt is not { } endsAt)
            {
                _clockPausedAt = null;
                return;
            }

            var paused = _clock.GetCurrentInstant() - pausedAt;
            _clockEndsAt = endsAt.Plus(paused < TalkPauseLimit ? paused : TalkPauseLimit);
            _clockPausedAt = null;
            BroadcastClock();
        }

        internal void BroadcastClock()
        {
            _clockBroadcastQueued = true;
            var packet = GenerateClock();
            _pending.Add(() => BroadcastAsync(packet));
        }

        public void StartRoomClock(int room, TimeSpan length) => Do(new StartRoomClockVerb(room, length));

        public void StopRoomClock(int room) => Do(new StopRoomClockVerb(room));

        public RoomClock? RoomClockOf(int room) => Ask<RoomClockOfQuery, RoomClock?>(new RoomClockOfQuery(room));

        private int PercentOfClockLeftNow()
        {
            if (_clockEndsAt is not { } endsAt || _clockLimit <= Duration.Zero)
            {
                return 0;
            }

            var left = endsAt - (_clockPausedAt ?? _clock.GetCurrentInstant());
            return (int)Math.Clamp(Math.Floor(100 * left.TotalMilliseconds / _clockLimit.TotalMilliseconds), 0, 100);
        }

        // Unlike the run's own clock, a recorded room clock names the time left twice, never its full length.
        internal EventPacket GenerateRoomClock(RoomClock clock)
        {
            var left = (int)(Math.Max(0, (clock.End - Elapsed).TotalMilliseconds) / 100);
            return new EventPacket { Type = EventPacketType.RedTimer, Parameter = left, SecondParameter = left };
        }

        private EventPacket GenerateClock()
        {
            var endsAt = _clockEndsAt ?? _clock.GetCurrentInstant();
            var remaining = Math.Max(0, (endsAt - (_clockPausedAt ?? _clock.GetCurrentInstant())).TotalMilliseconds);
            return new EventPacket
            {
                Type = EventPacketType.TSTimer,
                // The client keeps a waiting clock off screen, so it cannot count down before the start.
                State = AwaitsStart ? EventTimerState.Waiting : EventTimerState.Running,
                Parameter = (int)(remaining / 100),
                SecondParameter = (int)(_clockLimit.TotalMilliseconds / 100)
            };
        }
    }
}
