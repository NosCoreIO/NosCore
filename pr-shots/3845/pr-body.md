> **Merge order:** stacked on #3843 (Zenas). The chain is #3842 → #3843 → #3845 → #3844 → #3846, with the conflicts between them already resolved; GitHub retargets each PR to `master` once the one below it is merged.

Part of #3532 (other items there remain open).

`raid-mother-cuby.csx` is redone from a packet capture of the raid (one run, team of nine). The old script started on Jelly Entrance (2510) with a portal straight to the square and only the boss to kill.

## The raid as the capture shows it

| Step | Capture | Script |
|---|---|---|
| Start | The leader steps on the gate at 2510 20,5, confirms `#mkraid`, and the team lands in **2511 at 77,167** (`rsfp 0 1`); `evnt 1 0 24000` (40 min) | `StartingAt(77, 167)`, rooms 2511 (0,1) and 2512 (0,0), 40-minute clock. 2510 is no longer a room: it is the public map the gate stands on |
| Field monsters | 145 monsters sent on entry, vnums and cells as listed | Same vnums and cells |
| Objectives | `raidmbf 11 11 3 3 9 9 25`: 11 Cubies (283) and **3 levers** (1135 at 79,107 / 41,70 / 26,162). Each pull turns the lever to 1136 and drops the second counter | `WithObjective(KillMonster, 283, 11)`, `WithObjective(UseObject, 1135, 3)`, a locker on the 11 Cubies, three levers |
| Lever 79,107 | 30 Piis (37) around it at once | Same 30 cells |
| Lever 26,162 | 20 Poisonous Hamsters (100) at 33-64,93-98 at once | Same 20 cells |
| Lever 41,70 | Nothing | Nothing |
| Teleport levers | 1137 at 86,15 and 109,139. The puller (and their pets) is moved to **132,152** and **82,22**; the lever stays on (1138) | Two one-use levers that call a new `IInstanceRun.Teleport` |
| Way to the square | At `11 0 3 0`: `msgi 537` (A door has opened), then the portal at 154,11 turns from closed to open, leading to 2512 at 26,40 | Unlocks once the locker is clear and the three levers are on, with `ADoorHasOpened` |
| Square | `raidmbf 1 1 0 0`; Mother Cuby (282) at 26,28, one Weak Red Jelly (167) at 7,8; a closed portal at 26,40 back to 2511 | Same, closed back portal |
| Boss death | Killed 4 s after entry. Items thrown 8 s after the kill, gold 2 s later: 30 gold piles (1,025-1,976 each) and 16 item piles (1011 ×2, 1029, 13259 ×2, 2035, 2039, 2040, 2043, 2044 ×2, 2047 ×2, 2135 ×2, 2170) | `run.Throw` of those piles on the kill, then `Succeed` |
| Return | `evnt 10 0 -1 -1` and back to 2510 **29.8 s after the boss hit 0 HP** (27.8 s after `raidbf 0 1`). Each player lands where they stood before the raid (the capture's character at the gate, 20,5; the others on their own cells) | New `IInstanceRunHost.ReturnDelay` (10 s by default, as before); raids use 30 s. The raid service already sends players back to their saved cell |

A second raid capture (boss 2504) shows the same delay: 27.8 s from `raidbf 0 1` to `evnt 10`, 29.9 s from the kill. So the delay is set for every raid, not only this one.

Correction to the issue: the "3" in `raidmbf 11 11 3 3` counts the three objective levers, not Onyx Dragon's Shadows. The three 2371s in the capture each appear together with a `guri 31` from one player that names the same cell, so they are that player's summons.

## Client check (raid start, one player)
Scene: Tester, a level 40 adventurer, uses Mother Cuby's seal on Jelly Entrance, steps on the gate (20,5) and confirms. The local copy of the script allows a team of 1. "Before" is this PR's base, #3843.

| before (#3843) | this PR |
|---|---|
| ![before: the raid starts in a copy of Jelly Entrance (map name "Jelly Entrance", 20,50)](./1-before-start.png) | ![after: the raid starts in the field, map name "Adventure Zone" (2511), with the raid's own minimap](./2-after-start.png) |

On the loopback, the base sends `at 1 2510 20 50` after the confirm. This PR sends the team to 2511, with the 40-minute clock (`evnt 1 0 23999 24000`) in both. The levers, the teleport levers, the square and the thrown loot need a full run and are not shot here.

## Not confirmed by the capture

This single fast run could not show the following, so these values are unconfirmed:

- **Half-HP calls** of the Cubies at 32,95 (13 Wild Piis, 40) and 108,6 (10 Soft Pii Pods, 45, and 2 Soft Piis, 36). Both Cubies died in a single hit in the capture, so no half-HP moment existed. The four Cubies that did pass half HP while alive (137,59 / 26,33 / 52,16 / 136,153) called nothing. The engine already skips HP thresholds on a killing hit, so a one-hit kill calls nothing, as in the capture.
- **Teleport reach**: who is moved. The capture shows only the puller moving. The script uses a reach of 4 cells.
- **Square waves**: the first comes 30 s in, then one every 20 s. Each wave is 8 Weak Red Jellies (167), 10 Invisible Jellies (168), 7 Weak Pink (169) and 7 Weak Dark (170) at fixed cells. The capture's boss fell after 4 s, before any wave.

## Not in the capture, left out or open

- **Small Red Jellies (280)**: two groups of 10 appear without a spawn effect, around 57,66 (+34 s) and 47,50 (+48 s). They could come from the Cuby at 20,154 reaching half HP, but in the capture that Cuby died in a single hit 6 s before the first group, the groups are 40+ cells away from it, and no Cuby passed half HP at either moment. Their trigger is unknown, so they are not scripted. That Cuby has no call in the script.
- **Teleport destinations** were each seen once (132,152 and 82,22). The destination may be random around a point. Whether a teleport lever can be pulled again is not shown (each stayed on).
- **Waves moving to the boss**: the waves may walk to Mother Cuby. The engine has no move-to order, so they spawn and act as normal monsters.
- **Loot**: one run is one draw. The script throws exactly what this run dropped. The throw comes at once rather than 8-10 s later, because steps scheduled after `Succeed` do not run.
- **Back portal arrival**: the square's portal to 2511 stays closed in the capture. Its arrival is set to the field's portal cell (154,11), which never matters while it is shut.
- **Messages not scripted**: every counter step comes with `msgi 509` (New goal) right after its `raidmbf`, including the boss kill. That belongs with the `raidmbf`/`raidbf` HUD work (#3841), so it is not scripted here. The engine also says "The lever has been pulled" on each lever, which the capture never shows. That is engine behaviour shared with time-spaces, so it is left alone.
- **Mother Cuby's HP**: `rboss` shows 1,006,894 against 1,000,000 in `monster.dat`, so the HP comes from the data, not the script. Cuby HP in the capture is about 100k against 4,900 in the data. That is also data, not script.
- Team size 5-15 and levels 30-49 are unchanged. `rdlst 30 49` confirms the levels; nine players took part.

## Engine changes (small)

- `IInstanceRun.Teleport(room, from, radius, to)` moves the players within reach of a cell, with their pets and partners, to another cell of the room (as the on-map teleporters do).
- `IInstanceRunHost.ReturnDelay` defaults to the previous 10 s. `RaidHost` sets 30 s. A timeout keeps its 120 s.

## Tests

- `CsxInstanceScriptTests`: the field start, rooms, objectives, levers, portals and Cuby calls; the square opens only when the locker and all three levers are done (in any order); lever summons; teleport levers; wave timing; the loot thrown on the kill.
- `ScriptedInstanceRunTests`: the teleport moves only players within reach; the host's return delay is honoured.
- `RaidTests` (end to end): the Cuby team lands in 2511 at 77,167 and sees the eleven Cubies, the three counting levers and the closed portal at 154,11. The full-run test (reward and family mission) needs the whole field cleared now, so it moved to Glacerus (`raid-glacerus`: a lever, a portal, a boss). `WorldData` seeds both raids.
- `documentation/manual-test-plan.md`: the Mother Cuby checks follow the new flow.

---
_Generated by [Claude Code](https://claude.ai/code)_
