//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.I18N;
using NosCore.Packets.Enumerations;
using System;
using System.Linq;

namespace NosCore.Instances.Abstractions
{
    // What a step may do while one of its events runs. Each verb returns the event so they chain.
    public abstract class InstanceEvent<TSelf> where TSelf : InstanceEvent<TSelf>
    {
        private protected InstanceEvent(IInstanceRun run) => Run = run;

        private protected IInstanceRun Run { get; }

        // How many times longer the run's clock and its added time are: 2 in Loser Mode.
        public int ClockScale => Run.ClockScale;

        // Shown to everyone in the run.
        public TSelf Say(Game18NConstString message)
        {
            Run.Message(message);
            return (TSelf)this;
        }

        public TSelf Say(LanguageKey message, params object[] arguments)
        {
            Run.Message(message, arguments);
            return (TSelf)this;
        }

        public TSelf Unlock(params IPortal[] portals)
        {
            foreach (var portal in portals)
            {
                var (from, to) = PortalHandle.Of(portal);
                Run.UnlockPortal(from, to);
            }

            return (TSelf)this;
        }

        // Unlocks them and tells everyone in the run that a door has opened. Not for a time-space, whose doors
        // are announced by the run itself.
        public TSelf OpenDoor(params IPortal[] portals) => Unlock(portals).Say(Game18NConstString.ADoorHasOpened);

        public TSelf OpenDoor(IExit exit) => Unlock(exit).Say(Game18NConstString.ADoorHasOpened);

        public TSelf Lock(params IPortal[] portals)
        {
            foreach (var portal in portals)
            {
                var (from, to) = PortalHandle.Of(portal);
                Run.LockPortal(from, to);
            }

            return (TSelf)this;
        }

        public TSelf Unlock(IExit exit)
        {
            Run.UnlockExit(ExitHandle.Of(exit).Room.Key);
            return (TSelf)this;
        }

        // Scaled like the clock itself, so twice as much in Loser Mode.
        public TSelf AddTime(TimeSpan extra)
        {
            Run.AddClockTime(extra);
            return (TSelf)this;
        }

        // Starts the run's clock now, for a time-space whose clock waits until a room further in.
        public TSelf StartClock(TimeSpan length)
        {
            Run.StartClock(length);
            return (TSelf)this;
        }

        // Marks the kill-everything goal met, as the last fight's room clears.
        public TSelf CompleteKillAll()
        {
            Run.CompleteKillAll();
            return (TSelf)this;
        }

        // Takes a lever or key off the map, such as the key not chosen.
        public TSelf Remove(IButton button)
        {
            var handle = ButtonHandle.Of(button);
            Run.RemoveButton(handle.Room, handle.Id);
            return (TSelf)this;
        }

        public bool IsOpen(IPortal portal)
        {
            var (from, to) = PortalHandle.Of(portal);
            return Run.IsPortalOpen(from, to);
        }

        // Also once a time-space's lever has been pulled back since.
        public bool WasUsed(IButton button)
        {
            var handle = ButtonHandle.Of(button);
            return Run.TimesSwitchedOn(handle.Room, handle.Id) > 0;
        }

        // False while the room's own OnCleared steps run.
        public bool WasCleared(IRoom room) => Run.WasCleared(RoomHandle.Of(room).Key);

        public TSelf Succeed()
        {
            Run.Succeed();
            return (TSelf)this;
        }

        public TSelf Fail()
        {
            Run.Fail();
            return (TSelf)this;
        }
    }

    public sealed class RoomEvent : InstanceEvent<RoomEvent>
    {
        private readonly RoomHandle _room;

        internal RoomEvent(IInstanceRun run, RoomHandle room, short? killed = null) : base(run)
        {
            _room = room;
            Killed = killed;
        }

        // The monster whose fall raised an OnKills step; null for any other event.
        public short? Killed { get; }

        public RoomEvent Spawn(params IMonster[] monsters)
        {
            _room.Summon(Run, monsters);
            return this;
        }

        // Opens that NPC dialog for the players in the room; the run's clock waits while it is up, and with
        // standStill so do the monsters, NPCs and pets.
        public RoomEvent Dialog(int dialog, bool standStill = false)
        {
            Run.Dialog(_room.Key, dialog, standStill);
            return this;
        }

        // The room's line in the mission panel until the room is cleared.
        public RoomEvent Objective(LanguageKey objective)
        {
            Run.Objective(_room.Key, objective);
            return this;
        }

        // Starts the room's mission with an empty panel, for a fight that comes with no line.
        public RoomEvent Objective()
        {
            Run.Objective(_room.Key);
            return this;
        }

        // The room's red clock, which runs the room's Every and OnClockOut steps.
        public RoomEvent StartRoomClock(TimeSpan length)
        {
            _room.StartClock(Run, length);
            return this;
        }

        // Until the room's clock is stopped or runs out.
        public bool IsClockRunning => Run.RoomClockOf(_room.Key) is { } clock && Run.Elapsed < clock.End;

        // Takes the clock down before it runs out, so its waves and OnClockOut steps do not come.
        public RoomEvent StopRoomClock()
        {
            Run.StopRoomClock(_room.Key);
            return this;
        }

        public RoomEvent Spawn(params INpc[] npcs)
        {
            Run.SummonNpcs(_room.Key, npcs.Select(npc => NpcSpec.Of(npc).Spawn(_room)).ToArray());
            return this;
        }

        // Takes the living copies of those monsters out of the room without anyone killing them; with no
        // vnum, every living monster of the room.
        public RoomEvent Dismiss(params short[] vNums)
        {
            if (vNums.Length == 0)
            {
                Run.Dismiss(_room.Key);
                return this;
            }

            foreach (var vNum in vNums)
            {
                Run.Dismiss(_room.Key, vNum);
            }

            return this;
        }

        // The living NPCs of that kind in the room join the first player near them, as those placed with Escort do.
        public RoomEvent Escort(short vNum)
        {
            Run.EscortNpcs(_room.Key, vNum);
            return this;
        }

        // Shown only to the players standing in the room.
        public RoomEvent SayToRoom(Game18NConstString message)
        {
            Run.Message(_room.Key, message);
            return this;
        }

        // Like SayToRoom, but waits for the next player to come in when nobody is in the room.
        public RoomEvent Announce(Game18NConstString message)
        {
            Run.Announce(_room.Key, message);
            return this;
        }

        public RoomEvent SayToRoom(LanguageKey message, params object[] arguments)
        {
            Run.Message(_room.Key, message, arguments);
            return this;
        }

        // That long after this event, in the same room.
        public RoomEvent After(TimeSpan delay, Action<RoomEvent> step)
        {
            Run.At(Run.Elapsed + delay, later => step(new RoomEvent(later, _room)));
            return this;
        }

        // From this event on, a round every interval for the rest of the run, the first one that long from now
        // unless from says otherwise. With a spread, each gap is drawn anew within that much either side of the
        // interval. Each round's own After steps count from the start of that round.
        public RoomEvent Every(TimeSpan interval, Action<RoomEvent> round, TimeSpan? from = null, TimeSpan spread = default) =>
            Every(interval, (now, _) => round(now), from, spread);

        // The same, telling each round its number, counted from 0.
        public RoomEvent Every(TimeSpan interval, Action<RoomEvent, int> round, TimeSpan? from = null, TimeSpan spread = default)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(spread, TimeSpan.Zero);
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, spread);
            Round(Run.Elapsed + (from ?? interval), interval, spread, round, 0);
            return this;
        }

        private void Round(TimeSpan at, TimeSpan interval, TimeSpan spread, Action<RoomEvent, int> round, int number) =>
            Run.At(at, now =>
            {
                round(new RoomEvent(now, _room), number);
                var gap = interval + (spread * (2 * Random.Shared.NextDouble() - 1));
                Round(at + gap, interval, spread, round, number + 1);
            });

        // A raid portal on that cell: whoever steps on it brings every player in the room, with their team mates,
        // to the arrival cell.
        public RoomEvent TeamPortal(Spot at, Spot arrival)
        {
            Run.SpawnTeamPortal(_room.Key, at, arrival);
            return this;
        }

        // The piles land up to spread cells around that cell.
        public RoomEvent Throw(Spot around, int spread, params ItemPile[] piles)
        {
            Run.Throw(_room.Key, around, spread, piles);
            return this;
        }

        // Monsters this room brings in together, again and again, but only once none of the last call still stands.
        public ISquad Squad(params IMonster[] monsters) => new SquadHandle(_room, MonsterSpec.All(monsters));

        // Brings the squad in, unless some of those it brought last time still stand.
        public RoomEvent Call(ISquad squad)
        {
            SquadHandle.Of(squad).Call(Run);
            return this;
        }

        // The living monster of that kind jumps to a cell within reach of where it stands and lands with one of
        // the skills, picked at random; landed runs on the cell it lands on, in the same step.
        public RoomEvent Jump(short vNum, short reach, short[] skills, Action<RoomEvent, Spot>? landed = null)
        {
            ArgumentOutOfRangeException.ThrowIfZero(skills.Length, nameof(skills));
            if (Run.WhereIs(_room.Key, vNum) is not { } from)
            {
                return this;
            }

            var to = Run.RandomCell(_room.Key, from, reach);
            Run.Jump(_room.Key, vNum, to, skills[Random.Shared.Next(skills.Length)]);
            landed?.Invoke(this, to);
            return this;
        }

        // Moves the players standing within radius of the spot, with their pets and partners, to another cell.
        public RoomEvent Teleport(Spot from, short radius, Spot to)
        {
            Run.Teleport(_room.Key, from, radius, to);
            return this;
        }

        // That many players standing in the room, picked at random, are moved alone to the cell, each saying the
        // line when one is given; fewer move when fewer are standing.
        public RoomEvent TeleportRandomPlayers(short count, Spot to, Game18NConstString? says = null)
        {
            Run.TeleportRandomPlayers(_room.Key, count, to, says);
            return this;
        }

        // Everyone still on their feet in the other room, with their pets and partners, comes to that cell of this one.
        public RoomEvent BringEveryoneFrom(IRoom other, Spot to)
        {
            Run.BringEveryone(RoomHandle.Of(other).Key, _room.Key, to);
            return this;
        }

        // Every living monster of that kind in the room speaks the line.
        public RoomEvent SayAs(short vNum, Game18NConstString line)
        {
            Run.Say(_room.Key, vNum, line);
            return this;
        }

        // Every living monster of that kind in the room casts that skill on its next move.
        public RoomEvent Cast(short vNum, short skill)
        {
            Run.Cast(_room.Key, vNum, skill);
            return this;
        }

        // Every living monster of that kind in the room leaves the ground winding that skill up at whoever it
        // fights; until it lands it cannot be hit.
        public RoomEvent Leap(short vNum, short skill)
        {
            Run.Leap(_room.Key, vNum, skill);
            return this;
        }

        // Settles and shows with that effect where the leaping monsters of that kind come down: on the player each
        // leapt at, where that player stands now.
        public RoomEvent MarkLanding(short vNum, short effect)
        {
            Run.MarkLanding(_room.Key, vNum, effect);
            return this;
        }

        // The leaping monsters of that kind come down and their skill strikes around them.
        public RoomEvent Land(short vNum)
        {
            Run.Land(_room.Key, vNum);
            return this;
        }

        // Only while fewer than that many monsters are alive in the room.
        public RoomEvent IfFewerMonstersThan(int monsters, Action<RoomEvent> step)
        {
            if (Run.MonstersAlive(_room.Key) < monsters)
            {
                step(this);
            }

            return this;
        }

        // Only when someone is standing in the room as the event runs.
        public RoomEvent IfAnyoneInside(Action<RoomEvent> step)
        {
            if (Run.PlayersIn(_room.Key) > 0)
            {
                step(this);
            }

            return this;
        }

        public RoomEvent In(IRoom room) => new(Run, RoomHandle.Of(room));
    }

    public sealed class RunEvent : InstanceEvent<RunEvent>
    {
        internal RunEvent(IInstanceRun run) : base(run)
        {
        }

        public RoomEvent In(IRoom room) => new(Run, RoomHandle.Of(room));
    }
}
