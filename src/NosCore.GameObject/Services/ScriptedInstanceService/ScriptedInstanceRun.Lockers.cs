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

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    // Kill counts and levers that keep a room shut, boss bars and map buttons.
    public partial class ScriptedInstanceRun
    {
        private readonly Dictionary<int, short> _lockerGoals = [];

        public void SetMonsterLocker(int room, short count)
        {
            _lockerGoals[room] = count;
            _lockers[room] = count;
            _lockerVNums.Remove(room);
            _targetLockers.Remove(room);
            _pending.Add(() => _host.LockerChangedAsync(this, room));
        }

        public void SetMonsterLocker(int room, short count, short countedVNum)
        {
            _lockerGoals[room] = count;
            _lockers[room] = count;
            _lockerVNums[room] = countedVNum;
            _targetLockers.Remove(room);
            _pending.Add(() => _host.LockerChangedAsync(this, room));
        }

        public void SetTargetLocker(int room, short count)
        {
            _lockerGoals[room] = count;
            _lockers[room] = count;
            _lockerVNums.Remove(room);
            _targetLockers.Add(room);
            _pending.Add(() => _host.LockerChangedAsync(this, room));
        }

        public int LockerLeft(int room) => _lockers.GetValueOrDefault(room);

        // The kills the room's locker was set to wait for, and those it still waits for; both 0 without a locker.
        public (short Goal, short Left) LockerOf(int room) =>
            (_lockerGoals.GetValueOrDefault(room), _lockers.GetValueOrDefault(room));

        // The room's levers that an objective counts, and those still to be pulled.
        public (short Goal, short Left) LeversOf(int room)
        {
            var levers = _rooms[room].Buttons.Values.Where(CountsTowardsObjective).ToList();
            return ((short)levers.Count, (short)levers.Count(b => !b.IsOn));
        }

        private bool CountsTowardsObjective(MapButton button) =>
            _script.Definition.Objectives.Any(o => o.Kind == ObjectiveKind.UseObject && o.VNum == button.OffVNum);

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

        public bool IsButtonOn(int room, int button) =>
            _rooms[room].Buttons.TryGetValue(button, out var placed) && placed.IsOn;

        public int TimesSwitchedOn(int room, int button) =>
            _rooms[room].Buttons.TryGetValue(button, out var placed) ? placed.TimesSwitchedOn : 0;

        public void PlaceButton(int room, int button, Spot at, short offVNum, short onVNum, bool toggles = false, ButtonKind kind = ButtonKind.Lever)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(button, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(button, MapButton.LastId);
            var mapInstance = _rooms[room];
            var placed = new MapButton
            {
                MapButtonId = button,
                PositionX = at.X,
                PositionY = at.Y,
                OffVNum = offVNum,
                OnVNum = onVNum,
                Toggles = toggles,
                Kind = kind
            };
            _pending.Add(() => OnRoom(mapInstance, () =>
            {
                mapInstance.Buttons[button] = placed;
                return mapInstance.SendPacketAsync(placed.GenerateIn());
            }));
            if (CountsTowardsObjective(placed))
            {
                _pending.Add(() => _host.LockerChangedAsync(this, room));
            }
        }

        public void RemoveButton(int room, int button)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, () =>
                mapInstance.Buttons.TryRemove(button, out var removed)
                    ? mapInstance.SendPacketAsync(removed.GenerateOut())
                    : Task.CompletedTask));
        }

        public Task UseButtonAsync(Guid mapInstanceId, int button, long userId)
        {
            return RunAsync(async () =>
            {
                var room = RoomOf(mapInstanceId);
                if (room == null || EndState != null || _abandoned
                    || (_clockEndsAt is { } endsAt && _clockPausedAt == null && _clock.GetCurrentInstant() >= endsAt)
                    || !_rooms[room.Value].Buttons.TryGetValue(button, out var used)
                    || (used.IsOn && !used.Toggles))
                {
                    return;
                }

                used.IsOn = !used.IsOn;
                if (used.IsOn)
                {
                    used.TimesSwitchedOn++;
                    Advance(ObjectiveKind.UseObject, used.OffVNum);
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
                if (CountsTowardsObjective(used))
                {
                    _pending.Add(() => _host.LockerChangedAsync(this, room.Value));
                    if (used.IsOn)
                    {
                        _pending.Add(() => _host.GoalCountedAsync(this, room.Value));
                    }
                }

                await CallScriptAsync(run => _script.OnButtonUsed(run, room.Value, button));
            });
        }
    }
}
