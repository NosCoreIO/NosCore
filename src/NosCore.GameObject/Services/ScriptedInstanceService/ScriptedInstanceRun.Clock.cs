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
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    // The run clock, the start confirmation and the clocks of single rooms.
    public partial class ScriptedInstanceRun
    {
        private readonly Dictionary<int, int> _roomClockStarts = [];
        private Duration _clockLimit;

        // Loser Mode runs on a longer clock, and the time a script adds or takes scales with it.
        public int ClockScale { get; set; } = 1;

        public bool IsLoserMode { get; set; }

        public void StartClock(TimeSpan limit)
        {
            _clockLimit = Duration.FromTimeSpan(limit * ClockScale);
            if (AwaitsStart)
            {
                _clockPausedAt ??= _clock.GetCurrentInstant();
            }

            _clockEndsAt = (_clockPausedAt ?? _clock.GetCurrentInstant()).Plus(_clockLimit);
            BroadcastClock();
        }

        // Until the start is confirmed, the way out of the first room asks the player who opened the run
        // whether to start, and the clock waits. A player who joined them is told they cannot move yet
        // and stays. Every yes from the first room lets its player through; only the first starts the clock.
        public async Task<bool> AskToStartAsync(ClientSession session)
        {
            var asked = false;
            await RunAsync(() =>
            {
                if (!AwaitsStart || EndState != null || _abandoned || !session.HasPlayerEntity
                    || RoomOf(session.Character.MapInstance.MapInstanceId) is not { } room || room != FirstRoom)
                {
                    return Task.CompletedTask;
                }

                asked = true;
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

        public async Task<bool> ConfirmStartAsync(ClientSession session)
        {
            var confirmed = false;
            await RunAsync(() =>
            {
                if (!_host.AsksToStart || EndState != null || _abandoned || !session.HasPlayerEntity
                    || RoomOf(session.Character.MapInstance.MapInstanceId) is not { } room || room != FirstRoom
                    || (!_startConfirmed && !MayStart(session)))
                {
                    return Task.CompletedTask;
                }

                confirmed = true;
                var starting = !_startConfirmed;
                _startConfirmed = true;
                if (starting && _clockPausedAt is { } heldSince && _clockEndsAt is { } endsAt)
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
                    var cell = GenerateRoom(first);
                    _pending.Add(() => session.SendPacketAsync(cell));
                }

                return Task.CompletedTask;
            });
            return confirmed;
        }

        // The player who opened the run starts it; once they have left it, whoever is still there may.
        private bool MayStart(ClientSession session) =>
            _opener is not { } opener || opener == session.Character.CharacterId
            || !Players().Any(p => p.HasPlayerEntity && p.Character.CharacterId == opener);

        public void AddClockTime(TimeSpan extra)
        {
            if (_clockEndsAt is not { } endsAt)
            {
                return;
            }

            // The traces raise the limit only when the time left goes past it: 14 s left of 180 became 74 s
            // left of 180, 95 s left of 180 became 195 s left of 195.
            var added = Duration.FromTimeSpan(extra * ClockScale);
            _clockEndsAt = endsAt.Plus(added);
            var left = _clockEndsAt.Value - (_clockPausedAt ?? _clock.GetCurrentInstant());
            if (left > _clockLimit)
            {
                _clockLimit = left;
            }
            BroadcastClock();
            if (HeldForTalk)
            {
                FreezeClock();
            }
        }

        // Official runs hold the clock while a talk is open, but one left open past about 30 s let it run on.
        private static readonly Duration TalkPauseLimit = Duration.FromSeconds(30);

        private void PauseClock()
        {
            if (_clockEndsAt == null || _clockPausedAt != null || EndState != null)
            {
                return;
            }

            _clockPausedAt = _clock.GetCurrentInstant();
            BroadcastClock();
            FreezeClock();
        }

        // The client keeps counting a clock down on its own unless told to stand still, and a clock it
        // is sent starts it again, so a paused clock is held still every tick.
        private void FreezeClock() => _pending.Add(() => BroadcastAsync(Hold));

        private static GuriPacket Hold => new() { Type = GuriPacketType.FreezeTimer, Argument = 8 };

        private bool HeldForTalk => _clockPausedAt != null && _openDialogs.Count > 0;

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

        private void BroadcastClock()
        {
            _clockBroadcastQueued = true;
            var packet = GenerateClock();
            _pending.Add(() => BroadcastAsync(packet));
        }

        public void StartRoomClock(int room, TimeSpan length)
        {
            var start = _roomClockStarts[room] = _roomClockStarts.GetValueOrDefault(room) + 1;
            _roomClocks[room] = new RoomClock(start, Elapsed + length);
            var mapInstance = _rooms[room];
            var deciseconds = (int)(length.TotalMilliseconds / 100);
            _pending.Add(() => mapInstance.SendPacketAsync(new EventPacket
            {
                Type = EventPacketType.RedTimer,
                Parameter = deciseconds,
                SecondParameter = deciseconds
            }));
        }

        public void StopRoomClock(int room)
        {
            _roomClocks.Remove(room);
            var mapInstance = _rooms[room];
            _pending.Add(() => mapInstance.SendPacketAsync(new EventPacket
            {
                Type = EventPacketType.RedTimer,
                State = EventTimerState.Stopped
            }));
        }

        public RoomClock? RoomClockOf(int room) => _roomClocks.TryGetValue(room, out var clock) ? clock : null;

        private int PercentOfClockLeftNow()
        {
            if (_clockEndsAt is not { } endsAt || _clockLimit <= Duration.Zero)
            {
                return 0;
            }

            var left = endsAt - (_clockPausedAt ?? _clock.GetCurrentInstant());
            return (int)Math.Clamp(Math.Floor(100 * left.TotalMilliseconds / _clockLimit.TotalMilliseconds), 0, 100);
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
