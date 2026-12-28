//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.Instances.Abstractions
{
    // An instance declared in its constructor: its rooms, what they hold and the steps their events run.
    // The run's triggers are dispatched to the object they belong to, so a script never tests an id.
    public abstract class RoomScript : IInstanceScript
    {
        private readonly List<RoomHandle> _rooms = [];
        private readonly List<Action<IInstanceRun>> _setup = [];
        private readonly List<(TimeSpan At, Action<RunEvent> Step)> _timers = [];
        private Action<RunEvent>? _timeout;
        private Action<RunEvent>? _start;
        private TimeSpan? _clock;
        private ScriptedInstanceDefinition? _definition;

        private protected RoomScript(InstanceDefinitionBuilder builder) => Builder = builder;

        private protected InstanceDefinitionBuilder Builder { get; }

        public ScriptedInstanceDefinition Definition => _definition ??= Builder.Build();

        protected void Levels(byte minimum, byte maximum) => Builder.ForLevels(minimum, maximum);

        protected void Start(short x, short y) => Builder.StartingAt(x, y);

        // Another start cell: the members are dealt in joining order between the start cells.
        protected void AlsoStart(short x, short y) => Builder.AlsoStartingAt(x, y);

        protected void Requires(short vNum, short amount) => Builder.Requiring(vNum, amount);

        protected void RequiresCleared(short timeSpaceId) => Builder.RequiringCleared(timeSpaceId);

        // The run's clock, started as the first player enters.
        protected void Clock(TimeSpan limit) => _clock = limit;

        // A goal of the mission window: the exit only lets the party out once every one is met.
        protected void Objective(ObjectiveKind kind, short vNum, short count) => Builder.WithObjective(kind, vNum, count);

        // One counter filled by any of these vnums, such as talks of several ids.
        protected void Objective(ObjectiveKind kind, short[] vNums, short count) => Builder.WithObjective(kind, vNums, count);

        // With randomRare, each one is given a rarity of its own.
        protected void Reward(short vNum, short amount, bool randomRare = false) => Builder.WithReward(vNum, amount, randomRare: randomRare);

        protected void Special(short vNum, short amount) => Builder.WithSpecialReward(vNum, amount);

        protected void Reputation(int reputation) => Builder.WithReputation(reputation);

        // Its place on the mission map.
        protected IRoom Room(short mapVNum, byte x, byte y)
        {
            Builder.WithRoom(mapVNum, out var key, x, y);
            var room = new RoomHandle(this, key);
            _rooms.Add(room);
            return room;
        }

        protected static IMonster Monster(short vNum) => new MonsterSpec(vNum);

        protected static INpc Npc(short vNum) => new NpcSpec(vNum);

        protected static IItem Item(short vNum) => new ItemSpec(vNum);

        // Monsters of one kind, one on each of the cells.
        protected static IMonster[] Pack(short vNum, params (short X, short Y)[] cells) =>
            Array.ConvertAll(cells, cell => Monster(vNum).At(cell.X, cell.Y));

        // That long after the run started.
        protected void After(TimeSpan elapsed, Action<RunEvent> step) => _timers.Add((elapsed, step));

        // Once every one of the rooms has been cleared, as the last of them is, whatever the order.
        protected void OnAllCleared(IRoom[] rooms, Action<RunEvent> step)
        {
            var handles = rooms.Select(RoomHandle.Of).Distinct().ToList();
            foreach (var room in handles)
            {
                room.OnCleared(run =>
                {
                    if (!run.WasCleared(room.Key) && handles.All(other => other == room || run.WasCleared(other.Key)))
                    {
                        step(new RunEvent(run));
                    }
                });
            }
        }

        // As the first player enters, before the run's clock is shown.
        protected void OnStart(Action<RunEvent> step) => _start += step;

        // Before the run fails for running out of time; a step that ends the run another way stands.
        protected void OnTimeout(Action<RunEvent> step) => _timeout += step;

        internal void Setup(Action<IInstanceRun> step) => _setup.Add(step);

        // As the script declares a portal that leads on to another room; the way back of Connect is not one.
        internal virtual void WayAhead(RoomHandle from, RoomHandle to, Spot arrival)
        {
        }

        private protected virtual void MonsterKilled(IInstanceRun run, int room, short vNum) => RoomOf(room)?.MonsterKilled(run, vNum);

        private protected virtual void ExitReached(IInstanceRun run, int room)
        {
        }

        private protected virtual void TimedOut(IInstanceRun run) => _timeout?.Invoke(new RunEvent(run));

        void IInstanceScript.OnFirstEnter(IInstanceRun run)
        {
            _start?.Invoke(new RunEvent(run));
            if (_clock is { } limit)
            {
                run.StartClock(limit);
            }

            foreach (var step in _setup)
            {
                step(run);
            }

            foreach (var (at, step) in _timers)
            {
                run.At(at, timer => step(new RunEvent(timer)));
            }
        }

        // A monster's own OnDeath answers for its fall; the room answers for its count.
        void IInstanceScript.OnMonsterKilled(IInstanceRun run, int room, short vNum) => MonsterKilled(run, room, vNum);

        void IInstanceScript.OnRoomCleared(IInstanceRun run, int room) => RoomOf(room)?.Cleared(run);

        void IInstanceScript.OnRoomEntered(IInstanceRun run, int room) => RoomOf(room)?.Entered(run);

        void IInstanceScript.OnButtonUsed(IInstanceRun run, int room, int button) => RoomOf(room)?.ButtonUsed(run, button);

        void IInstanceScript.OnDialogClosed(IInstanceRun run, int room, int dialog) => RoomOf(room)?.DialogClosed(run, dialog);

        void IInstanceScript.OnItemCollected(IInstanceRun run, int room, short vNum) => RoomOf(room)?.ItemCollected(run, vNum);

        void IInstanceScript.OnExitReached(IInstanceRun run, int room) => ExitReached(run, room);

        void IInstanceScript.OnTimeout(IInstanceRun run) => TimedOut(run);

        private protected RoomHandle? RoomOf(int key) => _rooms.Find(room => room.Key == key);
    }
}
