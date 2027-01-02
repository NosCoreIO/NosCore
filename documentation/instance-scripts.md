# Writing an instance script

Every instance the game runs on its own copy of a map, time-spaces, raids, the Act 4 raids, the
ships and the scheduled events, is a C# script in `instances/`, compiled when it is first entered.
A script is found by its file name; when the file is missing the content it would run is left out,
with no error. Time-spaces have their own library, described first; everything else is written
against `InstanceScript`, described [at the end](#raids-ships-and-events).

## Time-spaces

A time-space script derives from `TimeSpaceScript` and declares everything in its constructor: the time-space, its
rooms, what each room holds and what happens when something happens to it. It overrides
nothing and never tests a room, dialog or button id: every event hangs off the object it belongs
to, and the library runs it for that object only.

One script object serves every run of its file. Anything a run changes (a room clock, a lever
pulled, a monster down) lives in the run, so a script holds no fields of its own.

### The shape

From `instances/timespace-09.csx`:

```csharp
public class TimeSpace9 : TimeSpaceScript
{
    public TimeSpace9() : base(9, "The Kovolt Riot")
    {
        Levels(18, 99);
        Start(8, 8);
        Requires(1012, 1);
        RequiresCleared(6);
        Lives(4);
        Clock(TimeSpan.FromSeconds(500));
        Objective(ObjectiveKind.KillMonster, 109, 1);
        Draw(162, 1);
        Draw(168, 1);
        Draw(174, 1);
        Special(1016, 1);
        Reward(721, 1);

        var entrance = Room(4014, 3, 2);
        var picket = Room(4004, 4, 2);
        var hall = Room(4004, 5, 2);

        entrance.Connect(new(17, 9), picket, new(0, 9), locked: false, backLocked: true);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        var (picketToHall, _) = picket.Connect(new(17, 9), hall, new(0, 9), backLocked: false);
        picket.OnEnter(r => r.Dialog(6175).Say(LanguageKey.TIMESPACE_MINERS_PROTESTING))
            .OnDialogClosed(6175, r => r
                .Spawn(Monster(105).At(6, 8), Monster(105).At(3, 10))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(picketToHall)
                .Say(Game18NConstString.QuickMissionComplete));

        hall.Spawn(Monster(105).At(15, 10), Monster(108).At(9, 9), Monster(108).At(1, 8));
        // ...
        eastHall.Spawn(
            Monster(105).At(7, 7),
            Monster(105).At(3, 9));
        eastHall.OnKills(1, r => r.Spawn(Monster(105).At(14, 9)))
            .OnKills(3, r => r.Spawn(Monster(108).At(10, 9), Monster(108).At(12, 8)));
    }
}

return new TimeSpace9();
```

Rooms are numbered by the order they are declared, which is also the order the run sets them up
in: portals, monsters, NPCs, levers and exits come in as they are declared.

### Declaring the time-space

| Call | Meaning |
|---|---|
| `Levels(min, max)`, `Start(x, y)`, `Requires(vnum, n)`, `Lives(n)` | Who may enter, where they land (each entry draws its own walkable cell within 4 of the start cell, so give the centre of the area), the stone's price, deaths the party can afford |
| `RequiresCleared(id)` | Only a player who has finished that other time-space may enter |
| `Solo()` | Entered alone: a player still in a group is told so and stays outside |
| `Clock(length)` | The run's clock, started as the first player enters |
| `Objective(kind, vnum, n)` | A goal in the mission window; the exit stays shut until every one is met |
| `KillAllMonsters()` | Adds "kill every monster" to the mission window, ticked by the step `CompleteKillAll()` |
| `ProtectNpc(announcesFall)` | Shows "protect the NPC" in the mission window. With `announcesFall`, its fall shows the failed-mission line before the score |
| `Reward`, `Draw`, `Special` | The reward chest |
| `RecordCost(gold)` | Lets a player pay that much gold at the entrance to try for the time-space's record |
| `GoldPerKill(n)`, `Reputation(n)` | The chest's gold for each monster the run killed (it may carry a fraction, the total being rounded down), also shown on the score, and the reputation it pays |
| `Room(map, x, y)` | A room, at its place on the mission map |
| `After(elapsed, step)` | A step that long after the run started |
| `OnStart(step)` | Steps as the first player enters, before the run's clock is shown |
| `OnAllCleared(rooms, step)` | Once every one of the rooms has been cleared, as the last of them is |
| `OnTimeout(step)` | Steps before the run fails for running out of time |

### Rooms and what they hold

| On a room | Meaning |
|---|---|
| `Spawn(monsters…)`, `Spawn(npcs…)`, `Spawn(items…)` | What the room holds from the start |
| `Connect(at, to, arrival, locked, backLocked)` | A portal each way, at leading to arrival and arrival back to at, returned as the pair `(There, Back)` to unlock later; the way back is locked like the way there unless `backLocked` says otherwise |
| `Portal(at, to, arrival, locked)` | A one-way portal, for a door with no way back; a room has one portal to each other room at most. In a raid the first player through brings everyone else |
| `Lever(at)` | A lever, with `OnUse(step)`; `Lever(at, off, on)` draws it with other vnums, such as a button. In a time-space a pulled lever can be pulled again: the script is not asked again, and the doors its first pull opened close, then reopen on the pull after |
| `Decoy(at, off, on)` | A lever like the others to pull, that no objective counts: the raid window leaves it out |
| `LeverOnOneOf(cells)` | A lever on one of those cells, picked anew for each run |
| `SculptureOnOneOf(cells, off, on)` | A sculpture on one of those cells, picked anew for each run |
| `Switch(at, off, on)` | A lever each use switches back and forth, with `OnSwitchedOn(step)`, `OnFirstSwitchedOn(step)` (after `OnSwitchedOn`, the first time only) and `OnSwitchedOff(step)` |
| `Sculpture(at, off, on)` | A sculpture, moved without a word, with `OnUse(step)` |
| `KeyAnywhere(vnum)` | A key on a walkable cell picked anew for each run, taken by whoever uses it |
| `KeysAnywhere(vnum, n)` | That many keys, each on its own walkable cell picked anew for each run, such as a choice between two keys |
| `KeyAt(at, vnum)` | A key on a fixed cell |
| `ClearedAfter(kills, vnum)` | The room counts as cleared once that many of its monsters of that vnum fall |
| `ClearedAfterTargets(kills)` | The room counts as cleared once that many of its `Target()` monsters fall |
| `Exit(at, locked)` | The way out, at most one per room, with `OnReached(step)`; reaching it wins the run, or with `WinsAfterDialog(id)` opens that talk and wins once it is closed |
| `OnEnter(step)` | The first time anyone enters |
| `OnCleared(step)` | When its last monster falls; in a time-space about two seconds later, unless another monster has come in by then |
| `OnKills(n, step)` | On the kill that brings the room's count to n, whichever of its monsters falls; dismissed monsters do not count; `Killed` on the event is the monster that fell, and the room's own clear has not been counted yet |
| `CountsNpcFalls()` | The fall of one of the room's own NPCs counts for `OnKills` too |
| `OnDialogClosed(dialog, step)` | The first time that dialog is closed |
| `Every(interval, step, from, times)` | While the room's clock runs: `from` after it starts (at once by default), then every interval, whenever someone is inside; only the first `times` calls when it is given |
| `OnClockOut(step)` | When the room's clock runs out; the clock is taken down after the step, and the room scores as a cleared one, as it does when `StopRoomClock` ends it early |
| `OnItemCollected(vnum, step)` | Each time someone in the room picks up an item of that vnum |

### Monsters

`Monster(vnum)` is a value: each call returns a new monster, so one can be the base of several.

| On a monster | Meaning |
|---|---|
| `At(x, y)` | A fixed cell |
| `Anywhere()` | A walkable cell picked on each spawn, away from the doors |
| `Around(x, y, radius)` | A walkable cell picked on each spawn, within radius of the cell |
| `Near(vnum, radius)` | Within radius of where the living monster of that kind stands as it spawns |
| `OnAPlayer(radius)` | Within radius of a player of the room still on their feet, picked on each spawn |
| `AtOneOf(cells…)` | One of those cells, picked on each spawn |
| `Count(n)` | That many copies, each placed on its own, so two may share a cell |
| `CountOneOf(a, b, …)` | One of those counts, picked on each spawn |
| `Target()` | One of those a `ClearedAfterTargets` locker counts |
| `SummonsWithin(radius)` | How far from itself the monsters its own skills bring in may appear |
| `JumpsWith(skills…)` | As one of those skills goes off, it lands on the cell its target stood on as it began the cast and strikes from there; nothing strikes it until then |
| `Talk(dialog)` | Clicking it opens that NPC dialog and it can't be attacked, until the room's own `Dialog(dialog)` is closed |
| `Says(line)` | A client line it speaks over its head as it appears; NPCs take it too |
| `OnDeath(step)` | When this monster falls. A room's next monsters come by its count of kills instead: `OnKills` |
| `OnHit(step)` | On each hit it survives |
| `OnFirstHit(step)` | Once, on the first hit it survives |
| `OnFirstKill(step)` | Once, as it first fells a player, one of their mates or an NPC |
| `OnHpBelow(percent, step)` | Once, on the hit that takes its HP below that share of its maximum |
| `Boss()` | Shows its HP bar to the players in its room |
| `Level(level)`, `Level(level, maxHp: hp)` | Another level than its kind's, with the HP, damage, defences and experience that go with it, or with that HP |
| `FallsAt(percent)` | Dies on the hit that leaves it with less than that share of its maximum HP |
| `Holds(skills…)` | Skills it never casts of its own accord, only when a step casts them or leaps with them |
| `Sound(skill, sounds)` | The sounds played around it as that skill is cast and as its blow lands |

`MonsterLevel(vnum, level)` in a time-space's constructor gives that level to every monster and NPC of the kind;
`Level` on one monster wins over it. A time-space's monsters have half their HP again for each player inside after the
first, counted as the start is confirmed; helpers a monster calls with a skill keep their own. An NPC in a time-space has twice the HP of its kind, whatever the script says.
It also walks about and gives chase, even a kind that stands still in the open world, until it follows a player.
Walkers in a time-space, monsters included, drift anywhere rather than around the cell they appeared on.

A monster needs one of `At`, `Anywhere` or `Around`. `Npc(vnum).At(x, y)` places an NPC. `.Escort()` makes it
follow the first player who reaches it. `.Protected()` fails the run if it falls, wherever it is; that failure
takes the place of its `OnDeath`. `Ally()` sets it on the monsters around it, whatever its kind would do, and `OnDeath(step)` runs
when it falls, in the room it was placed in even if it followed a player to another. `Item(vnum).At(x, y)` lays an item on the floor for anyone to pick up,
`Item(vnum).Anywhere()` on a walkable cell picked anew for each run.

`Objective(ObjectiveKind.CollectItem, vnum, n)` counts the items of that vnum picked up in the run, in the
mission window; a time-space won by picking one up says so with `OnItemCollected(vnum, r => r.Succeed())`.

### Steps

A step receives `r`, the event, and chains verbs on it. Steps of a room, its monsters, its lever
or its exit act in that room; `After` and `OnTimeout` steps reach a room with `r.In(room)`.

| Verb | Meaning |
|---|---|
| `Say(message)` | A line for everyone in the run: a `Game18NConstString` first, a `LanguageKey` when the client has no text |
| `Unlock(portals…)`, `Unlock(exit)` | Opens them. A time-space tells the room of each door itself, or the next player to come in when nobody is there |
| `OpenDoor(portals…)`, `OpenDoor(exit)` | For a raid: opens them and tells the run a door has opened |
| `Announce(message)` | A `Game18NConstString` for the players in the room, or for the next one to come in when nobody is there |
| `Lock(portals…)` | Shuts them again |
| `AddTime(length)` | More time on the run's clock, doubled in Loser Mode |
| `Succeed()`, `Fail()` | Ends the run |
| `StartClock(length)` | Starts the run's clock now, for a time-space whose clock waits for a room further in instead of `Clock` |
| `CompleteKillAll()` | Marks the kill-everything goal met, as the last fight's room clears |
| `Remove(lever)` | Takes a lever or key off the map, such as the key not chosen |
| `IsOpen(portal)`, `WasUsed(lever)`, `WasCleared(room)` | What the run has done so far, for a step that depends on another room; a room is not yet cleared while its own `OnCleared` steps run |
| `Spawn(monsters…)` | Brings monsters into the room |
| `Dialog(id, standStill)` | Opens that NPC dialog for the players in the room; with `standStill: true` the monsters, NPCs and pets there neither move nor attack until it is closed |
| `Objective(key)` | The room's line in the mission panel until it is cleared |
| `Objective()` | Starts the room's mission with an empty panel, for a fight that comes with no line |
| `StartRoomClock(length)` | The room's red clock, which drives `Every` and `OnClockOut` |
| `StopRoomClock()` | Takes the room's clock down early, so its waves and `OnClockOut` steps do not come |
| `SayToRoom(message)` | A line for the players standing in the room only |
| `Spawn(npcs…)` | Brings NPCs into the room |
| `Dismiss(vnums…)` | Takes the living monsters of those vnums out of the room; with no vnum, every living monster, as a holding room does when its clock ends |
| `Escort(vnum)` | The living NPCs of that vnum in the room join the first player near them and follow them, as those placed with `.Escort()` do |
| `After(delay, step)` | That long after this event, in the same room |
| `IfAnyoneInside(step)` | Only while someone stands in the room |
| `IfFewerMonstersThan(n, step)` | Only while fewer than that many monsters are alive in the room |
| `Every(interval, round, from, spread)` | From this event on, a round every interval for the rest of the run, the first one `from` from now (one interval by default); with a `spread`, each gap is drawn within that much either side of the interval; a round's own `After` steps count from that round, and a round written `(r, n) =>` is told its number from 0 |
| `Teleport(from, reach, to)` | Moves the players closer than reach to a cell, in a straight line, to another cell |
| `TeleportRandomPlayers(count, to, says)` | Moves that many players of the room, picked at random, alone to the cell, each saying the line |
| `BringEveryoneFrom(room, to)` | Everyone in the other room, the fallen too, with their pets and partners, comes to that cell of this one, as when a team follows its first member through a door; a `BossRaidScript` does it by itself for each `Portal` and for the way there of `Connect` |
| `SayAs(vnum, line)` | Every living monster of that kind in the room speaks the line |
| `Squad(monsters…)` | Monsters the room brings in together, made once per run, usually as the room is entered |
| `Call(squad)` | Brings the squad in, unless some of those its last call brought still stand |
| `squad.OnRouted(step)` | Each time every monster of a call has fallen |
| `TeamPortal(at, arrival)` | A raid portal inside the room: whoever steps on it brings everyone in the room, with their team mates, to the arrival cell |
| `Throw(around, spread, piles…)` | Throws the piles up to spread cells around that cell |
| `Cast(vnum, skill)` | Every living monster of that kind casts that skill on its next move |
| `Leap(vnum, skill)`, `MarkLanding(vnum, effect)`, `Land(vnum)` | A monster leaves the ground winding the skill up and cannot be hit, the cell it will come down on is shown, then it lands there and the skill strikes |
| `In(room)` | The same verbs, acting in another room |
| `ClockScale` | How many times longer the run's clock is: 2 in Loser Mode, for a line that names the time added |

A step that depends on what the run has done elsewhere uses a statement body. From
`instances/timespace-520.csx`, where the way north needs both the sculpture moved and the survival room run out:

```csharp
var northSculpture = room4.Sculpture(new(15, 15), 1048, 1049).OnUse(r =>
{
    r.Say(Game18NConstString.ObjectHasBeenMoved).Unlock(room4ToRoom3);
    if (r.IsOpen(room6ToRoom5))
    {
        r.Unlock(room10ToRoom11);
    }
});
```

A room held for a minute while waves come through it, from `instances/timespace-18.csx`:

```csharp
holdout.OnDialogClosed(6097, r => r
        .Spawn(Monster(338).At(20, 15))
        .Objective(LanguageKey.TIMESPACE_GOAL_SURVIVE_UNTIL_PORTAL_OPENS)
        .StartRoomClock(TimeSpan.FromSeconds(60)))
    .Every(TimeSpan.FromSeconds(30), r => r
        .Say(Game18NConstString.EnemiesReinforcements)
        .Spawn(Monster(338).At(11, 20), Monster(338).At(11, 22)))
    .OnClockOut(r => r
        .Unlock(holdoutToCrossing, crossingToDescent));
```

### Testing a script

`test/NosCore.Instances.Tests` loads every `timespace-*.csx` against a recording run and walks
from the first room to the exit, closing each dialog, clearing each room, pulling each lever, picking up
each item and killing each monster on the way. A script that leaves the exit out of reach fails there.

## Raids, ships and events

The other scripts derive from `InstanceScript`, set `Definition` in their constructor with
`InstanceDefinitionBuilder`, and override only the triggers they use. They hold no per-run state
either: a room is the key the builder handed back, and everything a run changes lives on the
`IInstanceRun` each trigger receives.

The four Glacernon boss raids (`act4-<raid>`) share one timeline, so they derive from `Act4BossRaidScript`
instead: the constructor passes the rooms, start cell, boss door, boss and reward, and the script only
supplies its entrance monsters, where the boss door lands players and each wave of guards.

A seal raid described room by room derives from `BossRaidScript`, which takes its id, title and boss. It is
declared like a time-space, with `Teams(min, max)`, `HelperReward(vnum, amount)`, `AlsoStart(x, y)` (another start cell the members are dealt
between), `WinsPerDay(n)`, `BossRoom(map, x, y)` (the room whose counter shows the boss to hunt), `HudValue(n)` (25 unless the raid says otherwise), `InAct6()`, `Loot(ownItem, leastGold, mostGold)` (or `Loot(items, gold…)` for a fixed one) and
`Gate(room, way, levers…)` (the way opens once the room is cleared and every lever is used; `QuietGate` opens it
without the door line, and `Gate(room, [way, back], levers…)` opens several at once) on top; the run is won when the boss falls, its items thrown around the cell it fell on six seconds later and its gold two seconds after them, and lost when the clock
runs out. A fight that comes back again and again is a round under `Every`, with its spawns drawn `Anywhere`
so each round lands somewhere new. From `instances/raid-draco.csx`:

```csharp
lair.OnEnter(fight =>
{
    var guards = fight.Squad(Monster(FlameGiant).Anywhere().Count(10), Monster(LavaSpirit).Anywhere().Count(10));
    fight.Every(LeapEvery, from: FirstLeap, round: leap => leap
        .Leap(LordDraco, Leap)
        .After(TimeSpan.FromSeconds(2), e => e.Spawn(Monster(Fireball).Anywhere().Count(20)))
        .After(TimeSpan.FromSeconds(4), e => e.Call(guards))
        .After(TimeSpan.FromSeconds(7), e => e.MarkLanding(LordDraco, LandingMark))
        .After(TimeSpan.FromSeconds(8.65), e => e.Land(LordDraco).Cast(LordDraco, AfterLanding)));
});
```

`RequiresWornAmulet(vnum, refusal)` turns away a member not wearing the amulet. Every seal raid derives from
`BossRaidScript`.

The Moritius ships (`moritius-ship-mukrash`, `moritius-ship-saint-maria`) derive from `MoritiusShipScript`,
which counts the crossing down every ten seconds. The other ships (`act4-ship`, `act5-ship`) derive from `ShipScript`, which takes the time the ship sails and gives
the departure warnings.

### Who starts a script

| Scripts | Started by |
|---|---|
| `timespace-NN` | A time-space stone or a time-space portal on the map, by its id |
| `raid-*` | A raid gate; `RaidGateScripts` in the parser names the script each gate runs, by the gate's map and cell |
| `act4-<raid>` | `Act4RaidService`, for each family of the side whose raid opened, through the gate on Glacernon's raid map |
| `act4-ship`, `act5-ship` | The ship services, on their departure schedule |
| `moritius-ship-*` | `MoritiusShipService`, for each passenger as they board |
| `instant-combat`, `ice-breaker`, `land-of-death`, `talent-arena`, `rainbow-battle`, `sheep-farm`, `bushi-king-defence`, `dodge-meteor` | Their event service, at the times listed under `Events` in `configuration/world.yml`, or a GM's `$Event` |

The `Events` list is per channel. An event starts at the times of day in `At`, or every `Every`
from midnight shifted by `Offset`, and announces itself with a countdown first.

### The definition

| Builder call | Meaning |
|---|---|
| `Named(id, label, title)` | The instance's id and names |
| `ForLevels(min, max)`, `ForTeams(min, max)` | Who may enter, and how many together |
| `Requiring(vnum, n)`, `RequiringCleared(timeSpaceId)` | What entering costs or needs |
| `RequiringWornAmulet(vnum, refusal)` | An amulet every member must wear to take part, and the line a player without it is shown |
| `StartingAt(x, y)`, `AlsoStartingAt(x, y)` | Where the players land in the first room; a raid deals its members in joining order between the start cells |
| `BoardedOn(x, y, width, height)` | The part of a ship's deck its passengers board on |
| `WithBoss(vnum)` | The monster a raid team's call for members names the raid by |
| `WithRaidHudValue(value)` | The last number of the raid's `raidbf` and `raidmbf` banners |
| `InAct6(raidfPackets)` | An Act 6 raid, which closes its members' team window before moving them in |
| `WithRoom(map, out key, x, y)` | A room on its own copy of the map, at its place on the mission map |
| `WithMapRoom(map, out key, npcs…)` | A room that keeps the map's own NPCs listed, such as a ship's deck |
| `WithReward`, `WithDraw`, `WithSpecialReward`, `WithConsolation`, `WithConsolationReputation`, `WithHelperReward`, `WithGold`, `WithGoldPerKill`, `WithReputation`, `WithFamilyExperience` | What a won run pays, and what a lost one does |
| `WithRecordCost(gold)` | The gold a record challenge asks before entry |
| `WithLives(n)` | Deaths the party can afford |
| `WithObjective(kind, vnum, n)`, `WithKillAllMonsters()`, `WithNpcToProtect()` | The mission window's goals |
| `WithSide(entry, bench, ring, orderTiles…)` | A side of a bout arena, such as the Talent Arena, and the tiles its fighters stand on to choose who fights first, second and third |
| `WithBase(from, to)` | A team's base area, such as in Rainbow Battle |

### Triggers

`OnFirstEnter` runs once, when the first player has finished entering, and is where a script
starts its clock and schedules the rest with `run.At(elapsed, step)`. The others are
`OnMonsterKilled`, `OnRoomCleared` (when a room's locker opens, or its last monster falls when it
has none), `OnRoomEntered`, `OnExitReached`, `OnButtonUsed`, `OnDialogClosed`, `OnItemCollected`
and `OnTimeout`.

### What a run can do

`IInstanceRun` documents each member; in short:

| Members | For |
|---|---|
| `Summon`, `SummonWave`, `SummonNpcs`, `EscortNpcs`, `Hunt`, `Dismiss`, `SetRates` | Monsters and NPCs, including the waves the instance's own data lists |
| `Throw`, `ThrowWhereFell`, `DropWave`, `PlaceItem` | Loot thrown around a spot or around the cell a boss fell on, items handed to a room, items on the floor |
| `Cast`, `Leap`, `MarkLanding`, `Land` | A monster's skill cast when the script says so, and a leap that takes it out of the fight until it lands |
| `SpawnPortal`, `SpawnTeamPortal`, `UnlockPortal`, `LockPortal`, `IsPortalOpen`, `BringEveryone`, `SpawnExit`, `UnlockExit`, `SpawnWayOut` | Ways between rooms and out |
| `SetMonsterLocker`, `SetTargetLocker`, `LockerLeft`, `MonstersAlive`, `KillsIn`, `WasCleared`, `PlayersIn` | Counting what is left |
| `PlaceButton`, `RemoveButton`, `IsButtonOn`, `TimesSwitchedOn`, `PlaceNpc`, `RandomCell` | Levers, switches, fixed NPCs and the walkable cells to put them on |
| `StartClock`, `AddClockTime`, `ClockScale`, `StartRoomClock`, `StopRoomClock`, `RoomClockOf`, `ShowCountdown` | The run's clock and a room's own |
| `SetPvp`, `OneSideStanding`, `CallFighters`, `OpenBout`, `FightersStanding`, `EndBout` | Player against player rooms and bouts |
| `Message`, `Objective`, `Dialog` | What the players read: a `Game18NConstString` first, a `LanguageKey` only when the client has no text |
| `CompleteKillAll`, `Succeed`, `Fail`, `Fail(reason)` | Ending the run. An Instant Combat tells its players the reason, a `Game18NConstString`, once they are back home |

A `MonsterSpawn` passed to `Summon` can say more about the monster than its place:

| `MonsterSpawn` field | Meaning |
|---|---|
| `IsBoss` | Shows its HP bar to the team |
| `IsTarget` | Marks it for the client as a monster the counter waits for; `SetTargetLocker(room, n)` opens the room after `n` of them fall, whatever else dies there |
| `SummonSpread` | How far from itself the monsters its own skills bring in may appear |
| `Jumps` | Skills it jumps with: as one goes off, the monster lands on the cell its target stood on as it began the cast and strikes from there; nothing strikes it until then |
| `Says` | A `Game18NConstString` the monster speaks in a bubble as it appears; an `NpcSpawn` takes the same field |
| `OrderedSkills` | Skills of its own the monster never picks by itself: it casts one only when `Cast` or `Leap` names it |
| `Sounds` | By skill, a `SkillSounds(atCast, atBlow)`: the sounds played around the monster as that skill's cast begins and as its blow lands |

A leap is three steps the script times itself. `Leap(room, vnum, skill)` has the monster wind the skill
up at whoever it is fighting; from then on it does nothing, cannot be hit and is dropped as a target.
`MarkLanding(room, vnum, effect)` settles the landing on the cell that player stands on at that moment
and shows it with a ground effect. `Land(room, vnum)` puts the monster there and has the skill strike
around it. `Cast(room, vnum, skill)` only asks for a skill on the monster's next move.

`Say(room, vnum, line)` has every living monster of that vnum in the room speak a line, and
`TeleportRandomPlayers` takes a line each player it moves says over their own head.

In a raid, every kill or lever the counters take off tells the team there is a new goal, and a
pulled lever says nothing more; a won raid also pays each member its `WithReputation`.

`CsxInstanceScriptTests` in `test/NosCore.Instances.Tests` loads these scripts against a recording
run and drives their triggers and clock; a new script gets its tests there.
