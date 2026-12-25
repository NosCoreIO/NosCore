//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Map;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Instances.Abstractions;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Lockers;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    // Locker and button state the verbs work on, boss bars, and a player using a button.
    public partial class ScriptedInstanceRun
    {
        private readonly Dictionary<int, short> _lockerGoals = [];

        public void SetMonsterLocker(int room, short count) => Do(new SetLockerVerb(room, count));

        public void SetMonsterLocker(int room, short count, short countedVNum) => Do(new SetLockerVerb(room, count, countedVNum));

        public void SetTargetLocker(int room, short count) => Do(new SetLockerVerb(room, count, Targets: true));

        // Only a time-space marks the monsters it waits for: one its room's locker or its kill objective counts.
        internal bool IsObjective(int room, short vNum) =>
            _host.TimeSpaceId != null
            && ((_lockerVNums.TryGetValue(room, out var counted) && counted == vNum)
                || _script.Definition.Objectives.Any(o => o.Counts(ObjectiveKind.KillMonster, vNum)));

        public int LockerLeft(int room) => Ask<LockerLeftQuery, int>(new LockerLeftQuery(room));

        internal void SetLocker(int room, short count, short? countedVNum, bool targets)
        {
            _lockerGoals[room] = count;
            _lockers[room] = count;
            if (countedVNum is { } vNum)
            {
                _lockerVNums[room] = vNum;
            }
            else
            {
                _lockerVNums.Remove(room);
            }

            if (targets)
            {
                _targetLockers.Add(room);
            }
            else
            {
                _targetLockers.Remove(room);
            }

            LockerChangedLater(room);
        }

        internal void LockerChangedLater(int room) => _pending.Add(() => _host.LockerChangedAsync(this, room));

        // The kills the room's locker was set to wait for, and those it still waits for; both 0 without a locker.
        public (short Goal, short Left) LockerOf(int room) =>
            (_lockerGoals.GetValueOrDefault(room), _lockers.GetValueOrDefault(room));

        // The room's levers that an objective counts, and those still to be pulled.
        public (short Goal, short Left) LeversOf(int room)
        {
            var levers = _rooms[room].Buttons.Values.Where(CountsTowardsObjective).ToList();
            return ((short)levers.Count, (short)levers.Count(b => b.TimesSwitchedOn == 0));
        }

        internal bool CountsTowardsObjective(MapButton button) =>
            button.Kind != ButtonKind.Decoy
            && _script.Definition.Objectives.Any(o => o.Kind == ObjectiveKind.UseObject && o.VNum == button.OffVNum);

        private IEnumerable<IPacket> BossBars(MapInstance room) =>
            _bosses.Keys.Where(b => b.Room == room)
                .Select(b => room.GetMonsterById(b.MonsterId))
                .OfType<MonsterComponentBundle>()
                .Where(m => m.IsAlive)
                .Select(m => (IPacket)m.GenerateRboss())
                .ToList();

        // A boss's bar is shown about once a second while it lives, and a last time with no HP left once it falls.
        private async Task ShowBossBarsAsync()
        {
            foreach (var boss in _bosses.Keys.ToList())
            {
                await OnRoom(boss.Room, () =>
                {
                    if (boss.Room.GetMonsterById(boss.MonsterId) is not { } monster)
                    {
                        _bosses.TryRemove(boss, out _);
                        return Task.CompletedTask;
                    }

                    if (!monster.IsAlive)
                    {
                        _bosses.TryRemove(boss, out _);
                    }

                    return boss.Room.SendPacketAsync(monster.GenerateRboss());
                });
            }
        }

        public bool IsButtonOn(int room, int button) => Ask<IsButtonOnQuery, bool>(new IsButtonOnQuery(room, button));

        public int TimesSwitchedOn(int room, int button) => Ask<TimesSwitchedOnQuery, int>(new TimesSwitchedOnQuery(room, button));

        public void PlaceButton(int room, int button, Spot at, short offVNum, short onVNum, bool toggles = false, ButtonKind kind = ButtonKind.Lever) =>
            Do(new PlaceButtonVerb(room, button, at, offVNum, onVNum, toggles, kind));

        public void RemoveButton(int room, int button) => Do(new RemoveButtonVerb(room, button));

        public Task UseButtonAsync(Guid mapInstanceId, int button, long userId)
        {
            return RunAsync(async () =>
            {
                // A script reads the lever's state, so the pull before this one is answered first.
                await GiveAnswersAsync();
                var room = RoomOf(mapInstanceId);
                if (room == null || IsOver
                    || (_clockEndsAt is { } endsAt && _clockPausedAt == null && _clock.GetCurrentInstant() >= endsAt)
                    || !_rooms[room.Value].Buttons.TryGetValue(button, out var used)
                    || !used.CanBeUsed)
                {
                    return;
                }

                used.IsOn = !used.IsOn;
                var turnedBack = used.TurnsBack && used.TimesSwitchedOn > 0;
                if (used.IsOn && !turnedBack)
                {
                    used.TimesSwitchedOn++;
                    if (used.Kind != ButtonKind.Decoy)
                    {
                        Advance(ObjectiveKind.UseObject, used.OffVNum);
                    }
                }

                var mapInstance = _rooms[room.Value];
                _pending.Add(() => OnRoom(mapInstance, async () =>
                {
                    if (used.Kind == ButtonKind.Key)
                    {
                        mapInstance.Buttons.TryRemove(button, out _);
                        await mapInstance.SendPacketAsync(new ServerGetPacket { VisualType = VisualType.Player, VisualId = userId, ItemId = button });
                        return;
                    }

                    await mapInstance.SendPacketAsync(used.GenerateOut());
                    await mapInstance.SendPacketAsync(used.GenerateIn());
                    if (used.Kind == ButtonKind.Sculpture || !_host.AnnouncesLeverPulls)
                    {
                        return;
                    }

                    await mapInstance.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.LeverHasBeenPulled));
                }));
                if (turnedBack)
                {
                    await AnswerAsync(() =>
                    {
                        TurnDoorsOf(used, room.Value);
                        return Task.CompletedTask;
                    });
                    return;
                }

                if (CountsTowardsObjective(used))
                {
                    LockerChangedLater(room.Value);
                    if (used.IsOn)
                    {
                        _pending.Add(() => _host.GoalCountedAsync(this, room.Value));
                    }
                }

                await AnswerAsync(async () =>
                {
                    PulledLever = used.TurnsBack ? used : null;
                    await CallScriptAsync(run => _script.OnButtonUsed(run, room.Value, button));
                    PulledLever = null;
                });
            });
        }

        internal bool LeversTurnBack => _host.LeversTurnBack;

        // The lever whose first pull the script is answering.
        internal MapButton? PulledLever { get; private set; }

        private void TurnDoorsOf(MapButton lever, int room)
        {
            foreach (var (from, to) in lever.OpenedDoors)
            {
                if (lever.IsOn)
                {
                    UnlockPortal(from, to);
                }
                else
                {
                    LockPortal(from, to);
                }
            }

            if (lever.OpenedDoors.Count > 0)
            {
                Message(room, lever.IsOn ? Game18NConstString.ADoorHasOpened : Game18NConstString.DoorIsLocked);
            }
        }
    }
}
