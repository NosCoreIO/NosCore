//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.I18N;
using NosCore.Packets.Enumerations;
using System;

namespace NosCore.Instances.Abstractions
{
    public interface IRoom
    {
        // What the room holds from the start of the run.
        IRoom Spawn(params IMonster[] monsters);

        IRoom Spawn(params INpc[] npcs);

        // Items lying on the floor for anyone to pick up.
        IRoom Spawn(params IItem[] items);

        // A one-way portal; the way back is a portal of the other room. The run tells portals apart by the
        // rooms they join, so a room has at most one portal to each other room.
        IPortal Portal(Spot at, IRoom to, Spot arrival, bool locked = true);

        // A portal each way: at leads to arrival in the other room, and arrival leads back to at. The way back
        // is locked like the way there unless backLocked says otherwise.
        (IPortal There, IPortal Back) Connect(Spot at, IRoom to, Spot arrival, bool locked = true, bool? backLocked = null);

        // Drawn as offVNum until it is used, then as onVNum; says it has been pulled.
        IButton Lever(Spot at, short offVNum = 1000, short onVNum = 1045);

        // Pulled like a lever, but no objective counts it.
        IButton Decoy(Spot at, short offVNum = 1000, short onVNum = 1045);

        // A lever that each use switches between offVNum and onVNum, saying each time it has been pulled.
        ISwitch Switch(Spot at, short offVNum, short onVNum);

        // A lever on one of these cells, picked anew for each run.
        IButton LeverOnOneOf(Spot[] oneOf, short offVNum = 1000, short onVNum = 1045);

        // Moved without a word when it is used.
        IButton Sculpture(Spot at, short offVNum, short onVNum);

        // A sculpture on one of these cells, picked anew for each run.
        IButton SculptureOnOneOf(Spot[] oneOf, short offVNum, short onVNum);

        // A key on a walkable cell of the room picked anew for each run, taken off the map by whoever uses it.
        IButton KeyAnywhere(short vNum);

        // A key at a fixed cell, taken off the map by whoever uses it.
        IButton KeyAt(Spot at, short vNum);

        // That many keys, each on its own walkable cell picked anew for each run.
        IButton[] KeysAnywhere(short vNum, int count);

        // The room counts as cleared once that many of its monsters of that vnum have fallen.
        IRoom ClearedAfter(short kills, short vNum);

        // The room counts as cleared once that many of its targets have fallen.
        IRoom ClearedAfterTargets(short kills);

        // A room has at most one exit: the run cannot tell two of them apart.
        IExit Exit(Spot at, bool locked = true);

        // The first time anyone enters the room.
        IRoom OnEnter(Action<RoomEvent> step);

        // When the room's last monster falls.
        IRoom OnCleared(Action<RoomEvent> step);

        // When the kill that brings the room's count to kills falls, whichever of its monsters it is.
        IRoom OnKills(int kills, Action<RoomEvent> step);

        // The fall of one of the room's own NPCs counts as a kill for OnKills too.
        IRoom CountsNpcFalls();

        // The first time someone closes that dialog after the room opened it.
        IRoom OnDialogClosed(int dialog, Action<RoomEvent> step);

        // While the room's clock runs: from that long after it starts (at once by default), then every
        // interval, whenever someone is inside; only the first times calls when it is given.
        IRoom Every(TimeSpan interval, Action<RoomEvent> step, TimeSpan from = default, int? times = null);

        // When the room's clock runs out; the clock is taken down after the step.
        IRoom OnClockOut(Action<RoomEvent> step);

        // Each time someone in the room picks up an item of that vnum.
        IRoom OnItemCollected(short vNum, Action<RoomEvent> step);
    }

    public interface IPortal;

    public interface IButton
    {
        IButton OnUse(Action<RoomEvent> step);
    }

    public interface ISwitch
    {
        // Each time it is switched on.
        ISwitch OnSwitchedOn(Action<RoomEvent> step);

        // Only the first time it is switched on, after its OnSwitchedOn steps.
        ISwitch OnFirstSwitchedOn(Action<RoomEvent> step);

        ISwitch OnSwitchedOff(Action<RoomEvent> step);
    }

    // Reaching an open exit wins the run once its own steps have run.
    public interface IExit
    {
        IExit OnReached(Action<RoomEvent> step);

        // Reaching it opens that talk for the room instead, and closing the talk wins the run.
        IExit WinsAfterDialog(int dialog);
    }

    // Each call returns a new monster, so one can be the base of several.
    public interface IMonster
    {
        IMonster At(short x, short y);

        // A walkable cell picked on each spawn, kept clear of the doors.
        IMonster Anywhere();

        IMonster Around(short x, short y, short radius);

        // One of these cells, picked on each spawn.
        IMonster AtOneOf(params Spot[] cells);

        // A walkable cell within radius of where the living monster of that kind stands as it spawns; anywhere
        // when none does.
        IMonster Near(short vNum, short radius);

        // A walkable cell within radius of a player of the room still on their feet, picked on each spawn;
        // anywhere when nobody stands there.
        IMonster OnAPlayer(short radius);

        // Each copy is placed on its own, so copies sent Anywhere or Around may share a cell.
        IMonster Count(int copies);

        // One of these counts, picked on each spawn.
        IMonster CountOneOf(params int[] copies);

        // One of those a target locker counts, marked as such for the players.
        IMonster Target();

        // Shows its HP bar to the players in its room.
        IMonster Boss();

        // Another level than its kind's, with the HP, damage and defences that go with it.
        IMonster Level(byte level, int? maxHp = null);

        // Dies on the hit that leaves it with less than that percentage of its maximum HP.
        IMonster FallsAt(byte percent);

        // How far from itself the monsters its own skills bring in may appear.
        IMonster SummonsWithin(short radius);

        // As one of those skills goes off, it lands on the cell its target stood on as it began the cast and strikes from
        // there. Nothing strikes it until then.
        IMonster JumpsWith(params short[] skills);

        // Skills it never casts of its own accord, only when a step casts them or leaps with them.
        IMonster Holds(params short[] skills);

        // The sounds played around it as that skill is cast and as its blow lands.
        IMonster Sound(short skill, SkillSounds sounds);

        // Clicking it opens that talk, until the room's own talk of that id is closed.
        IMonster Talk(short dialog);

        // Spoken over its head as it appears.
        IMonster Says(Game18NConstString line);

        IMonster OnDeath(Action<RoomEvent> step);

        // Each hit it survives; a hit that kills it runs OnDeath instead.
        IMonster OnHit(Action<RoomEvent> step);

        // Once, on the first hit it survives.
        IMonster OnFirstHit(Action<RoomEvent> step);

        // Once, as it first fells a player, one of their mates or an NPC.
        IMonster OnFirstKill(Action<RoomEvent> step);

        // Once, on the hit that takes its HP below that percentage of its maximum.
        IMonster OnHpBelow(byte percent, Action<RoomEvent> step);

        // The same, telling the step the cell the monster stands on then.
        IMonster OnHpBelow(byte percent, Action<RoomEvent, Spot> step);
    }

    public interface INpc
    {
        INpc At(short x, short y);

        // Joins the first player who comes near it and follows them.
        INpc Escort();

        // Fights the monsters around it beside the players, whatever its kind would do.
        INpc Ally();

        // The run fails if it falls.
        INpc Protected();

        // Spoken over its head as it appears.
        INpc Says(Game18NConstString line);

        INpc OnDeath(Action<RoomEvent> step);
    }

    public interface IItem
    {
        IItem At(short x, short y);

        // A walkable cell picked anew for each run.
        IItem Anywhere();
    }
}
