//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.I18N;
using NosCore.Packets.Enumerations;
using System;
using System.Collections.Generic;

namespace NosCore.Instances.Abstractions
{
    public readonly record struct Spot(short X, short Y);

    // Start counts the clocks started in that room, so a clock started again is told apart from the one it
    // replaced even when both end at the same Elapsed.
    public readonly record struct RoomClock(int Start, TimeSpan End);

    // Runs once, the first time the monster's HP falls below Percent of its maximum.
    public readonly record struct HpThreshold(byte Percent, Action<IInstanceRun> Step);

    // A bonus monster flashes while alive, and each one killed in a row adds to the run's combo.
    // OnDeath runs when this particular monster falls, OnHit on each hit it survives. IsHostile: false keeps a
    // monster that aggroes on sight from noticing anyone until it is attacked; it cannot make a peaceful monster
    // aggressive. A monster with a Dialog carries that talk of its room until someone closes it. A boss shows
    // its HP bar to the players in its room. A monster that Hatches turns into another once its time is up. A target
    // is marked for the players as one of those a target locker counts. A monster that Says a line speaks it as it appears.
    public readonly record struct MonsterSpawn(short VNum, Spot At, bool IsHostile = true, bool IsBonus = false,
        Action<IInstanceRun>? OnDeath = null, short Dialog = 0, Action<IInstanceRun>? OnHit = null,
        IReadOnlyList<HpThreshold>? OnHpBelow = null, bool IsBoss = false, Hatching? Hatches = null, bool IsTarget = false,
        Game18NConstString? Says = null);

    // A monster still alive that long after it came is replaced, on the cell it stands on, by the Into monster.
    public readonly record struct Hatching(TimeSpan After, short Into);

    // An escort joins the first player who comes near it, walks where that player's client sends it and goes
    // with them from room to room. The run fails if it falls, and that failure takes the place of its OnDeath.
    // A protected NPC stays where it is put, but its fall fails the run just as an escort's does.
    // An ally fights the monsters around it. An NPC that Says a line speaks it as it appears.
    public readonly record struct NpcSpawn(short VNum, Spot At, bool IsEscort = false, bool IsAlly = false,
        Action<IInstanceRun>? OnDeath = null, bool IsProtected = false, Game18NConstString? Says = null);

    // A lever says it has been pulled, a sculpture is moved without a word, and a key is taken
    // off the map by whoever uses it.
    public enum ButtonKind
    {
        Lever,
        Sculpture,
        Key
    }

    public readonly record struct ItemPile(short VNum, short Piles, int Amount);

    // The verbs a script may use. Everything a script can do to a running instance goes
    // through here, so the engine behind it - csx today - stays swappable.
    public interface IInstanceRun
    {
        // Time since the script started, which is when its first player finished entering.
        TimeSpan Elapsed { get; }

        // What the script keeps about this run between triggers: one script object serves every run, and each trigger
        // is handed a new view of it.
        IDictionary<string, object> State { get; }

        // Runs the step once the script has been going for that long, unless the run has ended.
        void At(TimeSpan elapsed, Action<IInstanceRun> step);

        void Summon(int room, params MonsterSpawn[] monsters);

        // Brings in the monsters the instance's own data lists for that wave, scattered over the room.
        void SummonWave(int room, byte wave);

        // Puts the items the instance's own data lists for that wave into the bag of each player in the room.
        void DropWave(int room, byte wave);

        // Throws each pile from the spot to a cell up to spread cells away on either axis, the way a boss throws its
        // loot when it falls.
        void Throw(int room, Spot around, int spread, params ItemPile[] piles);

        void SummonNpcs(int room, params NpcSpawn[] npcs);

        int MonstersAlive(int room);

        // Whether the room's last monster fell before the trigger being handled.
        bool WasCleared(int room);

        int PlayersIn(int room);

        // How many of the room's monsters have been killed so far; dismissed ones do not count.
        int KillsIn(int room);

        // True once the players in the room who are still in the fight are all on one side,
        // a group counting as one side.
        bool OneSideStanding(int room);

        void SetPvp(int room, bool isPvp);

        // Brings the monster in beside the player who entered the room last and sets it on them.
        void Hunt(int room, short vNum);

        // Takes that monster's living copies out of the room.
        void Dismiss(int room, short vNum);

        // Takes every living monster out of the room.
        void Dismiss(int room);

        // Multiplies what the room's monsters give in experience and drops.
        void SetRates(int room, int experience, int drops);

        void SpawnPortal(int fromRoom, Spot at, int toRoom, Spot arrival, bool locked = true);

        void UnlockPortal(int fromRoom, int toRoom);

        // A raid portal inside one room: whoever steps on it brings every player in the room, with their
        // team mates, to the arrival cell.
        void SpawnTeamPortal(int room, Spot at, Spot arrival);

        // Shuts an open portal again, so nobody can walk through it until it is unlocked.
        void LockPortal(int fromRoom, int toRoom);

        // An unlock takes effect once the current trigger returns, so it does not show here before then.
        bool IsPortalOpen(int fromRoom, int toRoom);

        // The way out of the instance; walking onto it once it is open calls OnExitReached.
        void SpawnExit(int room, Spot at, bool locked = true);

        void UnlockExit(int room);

        // A way home that is open at once and stays usable after the run has ended: whoever walks onto
        // it is sent back to where they came from.
        void SpawnWayOut(int room, Spot at);

        // A locker holds the room shut until that many of its monsters are dead.
        void SetMonsterLocker(int room, short count);

        // A locker that only that monster's deaths count towards.
        void SetMonsterLocker(int room, short count, short countedVNum);
        // A locker that only the deaths of the room's targets count towards.
        void SetTargetLocker(int room, short count);

        // Kills the room's locker still waits for; 0 once it has let go, or when it never had one.
        int LockerLeft(int room);

        // A walkable cell of the room picked at random, kept clear of the doors along its edges.
        Spot RandomCell(int room);

        // A walkable cell picked at random within radius of the spot, or the spot itself when there is none.
        Spot RandomCell(int room, Spot around, short radius);

        // A lever or switch drawn with offVNum until it is used, then with onVNum. Button ids run
        // from 1 to 99999 and are unique within their room. A toggling button can be used again
        // to switch it back; any other button is used once.
        void PlaceButton(int room, int button, Spot at, short offVNum, short onVNum, bool toggles = false, ButtonKind kind = ButtonKind.Lever);

        // Takes a placed button off the map, so it can no longer be used.
        void RemoveButton(int room, int button);

        bool IsButtonOn(int room, int button);

        // How many times a button has been switched on, counting the use the current trigger answers.
        int TimesSwitchedOn(int room, int button);

        // An NPC that stands where it is put for the rest of the run, such as a Rainbow Crystal.
        void PlaceNpc(int room, short vNum, Spot at);

        // Lays one item on that cell for anyone to pick up.
        void PlaceItem(int room, short vNum, Spot at);

        // Moves the players standing within radius of the spot, with their pets and partners, to a cell of the same room.
        void Teleport(int room, Spot from, short radius, Spot to);

        // Moves that many of the room's players still on their feet, picked at random, to a cell of the same room,
        // alone unless withMates brings their pets and partners along. Fewer move when fewer are standing. Each
        // player moved says the line, when one is given.
        void TeleportRandomPlayers(int room, short count, Spot to, Game18NConstString? says = null, bool withMates = false);

        // A monster swallows players, as Fafnir does: its dialog opens on each of them (the client shuts its windows
        // and drops its selection for it), they land with their pets and partners on that one cell and take the
        // card's effect. Fewer go when fewer are standing; nothing happens when the monster is not there.
        void Devour(int room, short vNum, short count, Spot to, int dialog, short card);

        // The swallowing dialog closes again for the players standing around a cell.
        void CloseDevour(int room, Spot at, short radius);

        // Has every living monster of that kind in the room cast that skill at its target on its next move, whatever
        // its own chance of casting it. A skill that strikes everywhere but one location spares that spot.
        void Cast(int room, short vNum, short skill, Spot? spared = null);

        // A cell a dowsing rod finds in the room, such as the one a boss's breath spares, until it is cleared.
        void HideSafeCircle(int room, Spot at);

        void ClearSafeCircle(int room);

        // The hidden circle shown to the room as the breath strikes on it (eff_g 821 9997 x y 0).
        void OpenSafeCircle(int room);

        // The opened circle taken down (eff_g 821 9997 0 0 1) and forgotten: the next one is still to be hidden.
        void CloseSafeCircle(int room);

        // Brings every living monster of that kind in the room back to its full HP.
        void Heal(int room, short vNum);

        // A skill no player can cast in the room, whoever it is aimed at: the cast is refused with "Cannot be used here".
        void ForbidSkill(int room, short skillVNum);

        // That kind of monster in the room casts that skill again no sooner than this from now, whatever its cooldown:
        // a boss whose skills come further apart than their data says.
        void RestSkill(int room, short vNum, short skill, TimeSpan rest);

        // Moves every player of one room, with their pets and partners, onto a cell of another room of the run,
        // as a raid team follows the first of them through a portal.
        void BringEveryone(int fromRoom, int toRoom, Spot to);

        // Sends the players standing within radius of the spot out of the instance, as if they had left it.
        void SendOut(int room, Spot from, short radius);

        // Gives the team more lives, for a raid that keeps a count of them.
        void AddLives(short lives);

        // Every living monster of that kind in the room speaks the line.
        void Say(int room, short vNum, Game18NConstString line);

        void StartClock(TimeSpan limit);

        // Gives the run's clock more time, raising its limit by as much times ClockScale.
        void AddClockTime(TimeSpan extra);

        // How many times longer this run's clock and its added time are, 2 in Loser Mode.
        int ClockScale { get; }

        // The room's own red clock, which ends nothing when it runs out.
        void StartRoomClock(int room, TimeSpan length);

        void StopRoomClock(int room);

        // The room's running clock; null while the room has none.
        RoomClock? RoomClockOf(int room);

        // Opens that NPC dialog for the players in the room.
        void Dialog(int room, int dialog);

        // Shows the room a clock that ends nothing when it runs out.
        void ShowCountdown(int room, TimeSpan length);

        // Bouts set one fighter from each side against each other while the others wait.
        // Sends each side's next fighter into the ring; false once a side has nobody left.
        bool CallFighters(int room);

        // Lets the fighters in the ring hit each other.
        void OpenBout(int room);

        // Fighters in the ring who are still on their feet.
        int FightersStanding(int room);

        // Sends the fighters still in the ring back to their bench with nobody winning the bout.
        void EndBout(int room);

        void Message(Game18NConstString message);

        // For a line that takes one number, such as the stone level in TimeSpaceCompleted.
        void Message(Game18NConstString message, long value);

        // A centred line the client has no text for, in each player's own language.
        void Message(LanguageKey message, params object[] arguments);

        // Lines shown only to the players standing in one room, as a room's own events are.
        void Message(int room, Game18NConstString message);

        // A line in the middle of the screen of the players standing in one room (msgi 3), as a boss's warnings are.
        void Announce(int room, Game18NConstString message);

        void Message(int room, LanguageKey message, params object[] arguments);

        // The room's line in the mission panel, shown to whoever is in it until the room is cleared.
        void Objective(int room, LanguageKey objective);

        // Marks the run's kill-everything objective met, so the mission window shows it done and the exit
        // no longer waits on it. Scripts do so as the last fight's room clears.
        void CompleteKillAll();

        void Succeed();

        void Fail();
    }

    // One script object serves every run of its file, so per-run state belongs to the run.
    public interface IInstanceScript
    {
        ScriptedInstanceDefinition Definition { get; }

        void OnFirstEnter(IInstanceRun run);

        void OnMonsterKilled(IInstanceRun run, int room, short vNum);

        // When the room's locker opens or, in a room without one, when its last monster falls.
        void OnRoomCleared(IInstanceRun run, int room);

        // The first time anyone enters the room.
        void OnRoomEntered(IInstanceRun run, int room);

        void OnExitReached(IInstanceRun run, int room);

        void OnButtonUsed(IInstanceRun run, int room, int button);

        // The first time someone closes a dialog the run opened in the room.
        void OnDialogClosed(IInstanceRun run, int room, int dialog);

        // When someone in the room picks up an item.
        void OnItemCollected(IInstanceRun run, int room, short vNum);

        void OnTimeout(IInstanceRun run);

        // When a monster of the room has cast one of its own skills, after the blow has landed.
        void OnMonsterCast(IInstanceRun run, int room, short vNum, short skill) { }
    }

    // Scripts subclass this so they only override the triggers they use.
    public abstract class InstanceScript : IInstanceScript
    {
        public ScriptedInstanceDefinition Definition { get; protected init; } = new();

        public virtual void OnFirstEnter(IInstanceRun run) { }

        public virtual void OnMonsterKilled(IInstanceRun run, int room, short vNum) { }

        public virtual void OnRoomCleared(IInstanceRun run, int room) { }

        public virtual void OnRoomEntered(IInstanceRun run, int room) { }

        public virtual void OnExitReached(IInstanceRun run, int room) { }

        public virtual void OnButtonUsed(IInstanceRun run, int room, int button) { }

        public virtual void OnDialogClosed(IInstanceRun run, int room, int dialog) { }

        public virtual void OnItemCollected(IInstanceRun run, int room, short vNum) { }

        public virtual void OnTimeout(IInstanceRun run) { }

        public virtual void OnMonsterCast(IInstanceRun run, int room, short vNum, short skill) { }
    }
}
