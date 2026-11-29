Part of #3533

Scripts time-spaces 69 to 73 ("Le combat contre Treekun", "Un ver bizarre", "Le chien noir", "Troupe d'Érikiel", "Recturus Poudrozieux"; numbered 71 to 75 in game, levels 71 to 75).

## Runs the scripts are built from
- 69: two clears (the first one was captured from its sixth room on).
- 70 and 71: one full clear each.
- 72: one clear that explored 15 of its 19 rooms.
- 73: a failed try that went through all 20 rooms and ran out of its 1500 s clock in the last one, then a clear that skipped four rooms.

## What the trace shows, and what the scripts do
- **Stones:** levels, seeds of power (7, 7, 8, 8, 8), draws (1012 x5, 1013 x3, then 2218 x3 / 2224 x2 / 2217 x2 / 2231 x2 / 2226 x2), lives from the mission window (2, 2, 2, 1, 2), clocks (1800, 1800, 1500, 1500, 1500 s) and the reputation each clear paid (710, 1080, 730, 740, 1125).
- **Waves come on the room's kill count, whichever monster falls.** The two runs of 69 killed in other orders and got the same waves on the same counts, and 73's two tries agree. So every room uses `OnKills(n)`, not `OnDeath` chains.
- **Grids and doors:** each room's map comes from its `at`/`c_map` line. Every door comes from the room's `gp` lines; their destination ids map to the rooms the player left. Each arrival cell is the far room's door back. Locked doors (type 1) open when the room's event opens them. Doors that stay type 1 for the whole run never open.
- **Room goals:** rooms that show "Élimine tous les ennemis !" open their doors on clear with `ADoorHasOpened` and `QuickMissionComplete`. Rooms that show "Élimine tous les opposants." end on a talk instead (70: 7125, 72: 7136, 73: 7140 and 7142). That second goal is a new `LanguageKey`.
- **69:**
  - Goals: Treekun (466) x1 and talk 7120 (the window's talk counter goes 0/1 → 1/1 as it closes).
  - The yak rooms end as the warrior yak, then the mage yak, falls; the yaks still standing walk off (`ClearedAfter` + `Dismiss`).
  - Treekun comes on the third kill of its room. Its fall opens both doors and opens talk 7122.
- **70:**
  - The exit of the last room opens talk 7127, and the run is won once it is closed (`WinsAfterDialog`).
  - The room with the giant larva (470) ends as it falls.
  - One room opens a door on entry.
- **71:**
  - Goal is the great hellhound (482), and there is no exit (`minfo 0 0`); its fall wins the run.
  - Two holdouts:
    - 150 s: 8, 8, 16, 16, 16 hellhounds every 30 s.
    - 200 s: 8 x4, then 16 x3.
  - A lever room (1000 → 1045) brings its pack.
  - A den stays empty until the second holdout ends.
  - The east crossing's doors open as the north holdout ends (south door), and as the south den is cleared (north and east doors).
- **72:**
  - The troupe (NPC 460) follows the party (escort, NPC to protect).
  - A sealed key (1057) opens the key room's way on and the door to the last stand.
  - The last stand sends five fixed waves in 150 s, then opens the exit and talk 7138.
- **73:**
  - Recturus (NPC 464) follows the party (escort, NPC to protect).
  - Goal is ten Enkidus (483).
  - The last room opens the exit and its way back as it is cleared.
- Every exit says `PleaseWait` when reached, as in the trace.

## Engine
1. **Gold per kill can be a fraction.** Each script sets its own per-kill amount: 241.4 for 69, whose two clears paid 15 932 for 66 kills and 16 656 for 69. The clears of 70, 72 and 73 fit amounts set the same way. `GoldPerKill` now takes a decimal, and the chest rounds the total down.
2. **New room goal:** `TIMESPACE_GOAL_KILL_ALL_OPPONENTS` ("Élimine tous les opposants."), in the English and French resources. #3882 (time-spaces 74 to 78) adds the same key; whichever merges second keeps a single copy.
3. **Carried from other open PRs, unchanged, so this PR builds on master alone.** Each sits in its own commit and drops out if its PR merges first:
   - `OnKills(n)`, `KillsIn` and `Exit(...).WinsAfterDialog(id)`: came from #3852, now on master; the copy has dropped out.
   - `ObjectiveKind.Conversation`: the engine part of #3849, merged with the mission-window changes of #3859.

## Tests
- `NosCore.GameObject.Tests`: 3564/3564 passed. Includes the fractional-gold test and the talk-counter tests.
- `NosCore.Instances.Tests`: 424/424 passed, including:
  - 15 new capture tests:
    - Treekun's waves and the end of its fight.
    - The goals of 69.
    - Gold and reputation of the clears.
    - The den talks of 70 and its exit talk.
    - Both holdouts of 71 and its win on the hellhound.
    - The troupe, last stand and sealed key of 72.
    - Recturus, the Enkidu goal and the last battle of 73.
  - The NPC-to-protect rows (72 and 73 have one, 69 to 71 do not).
  - The generic script tests (reachability of the way out, exit win, every trigger).

## Client check: time-space 69

Tester (level 90, 30 Seeds of Power) stands on the time-space 69 stone on Fir Forest's Edge (map 109, 75,55); the monsters of that map are made non-hostile for the shot. The stone's panel opens the same on both, then START is pressed.

![The stone panel: Le combat contre Treekun, Lv. 71~99, 7 Seeds of Power](./1-stone-panel.png)

| master | this branch |
|---|---|
| ![master: START does nothing; Tester is still on Fir Forest's Edge, no seed used](./2-master-after-start.png) | ![branch: Tester is in the first room, "You have used 7x Seed of Power", the mission window lists Escape to Exit, Treekun 0/1 and Conversation 0/1](./3-branch-after-start.png) |

Only the entry of 69 is shot; 70 to 73 and the rooms past the first are not.

## Unknowns
- **72 (partial):** rooms (3, 3), (5, 3), (6, 3) and (7, 3) were never entered. Their maps, monsters and events are unknown, so they and the locked doors to them are left out. Five sealed keys lay in room (5, 5). Only the one taken is known (it made the rest vanish), so the script lays one key on a random cell. Listed at the top of the script.
- **73:** the Enkidus of three rooms landed on different cells in each try, so they come `Anywhere`. The maple devils' (191) mosquito summons are their own skill and are not scripted. Listed at the top of the script.
- **71's gold:** the chest paid 13 000 gold for 205 kills, which does not fit the per-kill amounts of the other four. The script keeps an amount in line with the others (248.2).
- **Bonus monster:** the monster marked as the bonus (effect 826) differed between the two runs of 69, so it may be drawn for each run. The scripts keep the one seen in the fuller run.
- **Doors 71 opens elsewhere:** in 71, the trace shows the east crossing's doors open, with `ADoorHasOpened`, only as it is next entered. The script opens them as their condition is met.
- **Unknown clear rule:** whether the kill-all rooms of 69 and 70 also clear on their captain alone, outside the rooms where the trace shows it.

---
_Generated by [Claude Code](https://claude.ai/code)_
