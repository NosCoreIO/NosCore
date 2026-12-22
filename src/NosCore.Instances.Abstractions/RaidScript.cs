//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using System;

namespace NosCore.Instances.Abstractions
{
    // Levers in a room that, all pulled once the room's locker is open, unlock its way to the next room.
    // Buttons 1 to Counted are the ones that count; a room can hold more levers than that.
    public sealed record LeverGate(int Room, int Next, Spot[] Levers, short Off, short On, bool Announced = true)
    {
        public int Counted { get; init; } = Levers.Length;
    }

    // What the boss leaves where it stood.
    public sealed record BossDrop(Spot At, int Spread, ItemPile[] Loot);

    // A seal raid: a clock that fails the run when it runs out, lever gates between rooms, and the run won when
    // the definition's boss falls.
    public abstract class RaidScript : InstanceScript
    {
        private readonly TimeSpan _length;

        protected RaidScript(TimeSpan length)
        {
            _length = length;
        }

        protected LeverGate[] Gates { get; init; } = [];

        protected BossDrop? Drop { get; init; }

        // The rooms' monsters, portals and lockers.
        protected abstract void Prepare(IInstanceRun run);

        public sealed override void OnFirstEnter(IInstanceRun run)
        {
            run.StartClock(_length);
            Prepare(run);
            foreach (var gate in Gates)
            {
                for (var i = 0; i < gate.Levers.Length; i++)
                {
                    run.PlaceButton(gate.Room, i + 1, gate.Levers[i], gate.Off, gate.On);
                }
            }
        }

        public override void OnRoomCleared(IInstanceRun run, int room) => OpenGates(run, room);

        public override void OnButtonUsed(IInstanceRun run, int room, int button) => OpenGates(run, room);

        public override void OnMonsterKilled(IInstanceRun run, int room, short vNum)
        {
            if (vNum != Definition.BossVNum)
            {
                return;
            }

            if (Drop != null)
            {
                run.Throw(room, Drop.At, Drop.Spread, Drop.Loot);
            }

            run.Succeed();
        }

        public override void OnTimeout(IInstanceRun run) => run.Fail();

        private void OpenGates(IInstanceRun run, int room)
        {
            foreach (var gate in Gates)
            {
                if (gate.Room == room && IsReady(run, gate))
                {
                    run.UnlockPortal(gate.Room, gate.Next);
                    if (gate.Announced)
                    {
                        run.Message(Game18NConstString.ADoorHasOpened);
                    }
                }
            }
        }

        private static bool IsReady(IInstanceRun run, LeverGate gate)
        {
            if (run.LockerLeft(gate.Room) > 0 || run.IsPortalOpen(gate.Room, gate.Next))
            {
                return false;
            }

            for (var button = 1; button <= gate.Counted; button++)
            {
                if (!run.IsButtonOn(gate.Room, button))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
