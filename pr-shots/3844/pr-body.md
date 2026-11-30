> **Merge order:** stacked on #3845 (Cuby). The chain is #3842 → #3843 → #3845 → #3844 → #3846, with the conflicts between them already resolved; GitHub retargets each PR to `master` once the one below it is merged.

Part of #3841. Uses NosCore.Packets 65.0.0 (released, with NosCoreIO/NosCore.Packets#694 and #695).

All behaviour below follows the Mother Cuby and Zenas raid packet traces.

### What a raid now sends
- **`raidbf 0 0 <v>`**: each member's start banner. Sent once per member, on their first room; entering the boss room later does not send it again. **`raidbf 0 1 <v>`**: sent to every member when the raid is won. In the traces it comes as the boss dies, and every raid script here ends on its boss.
- **`raidmbf <goal> <left> 0 0 <livesLeft> <lives> <v>`**: sent when a member arrives in a room, when a room's locker is set or counts a kill (to that room's players), and when a member falls (to everyone).
  - The first pair is the room's monster locker. In the trace it is `11 11` → `11 0` for the Cubies, then `1 1` → `1 0` for Mother Cuby.
  - Lives start at the team size when the raid starts and drop by one per fall. Zenas went from `15 15` to `14 15` and stayed at 14 after the member was revived.
  - The second pair is always 0 0: the trace shows Cuby's first room counting `3 3` → `3 0` beside the Cubies, but not what drives it, so it isn't wired.
- **`rboss 3 <id> <hp> <maxHp> <vnum> 0`**: sent for a monster summoned with the new `MonsterSpawn(..., IsBoss: true)`.
  - It goes right after the boss's `in`, and to a player arriving in its room.
  - Then once a second (on the run tick) to its room, which matches the traced cadence of about 1 s.
  - Once the boss has fallen, the bar is sent one last time with 0 HP and then stops.
  - A script flag is needed because `MonsterType.Boss` isn't set for Zenas (2504).
- **`throw <vnum> <id> <fromX> <fromY> <toX> <toY> <amount>`**: `run.Throw` (the Glacernon raids' loot) now sends this instead of `drop`. In the traces the thrown ids are never sent as `drop`, and the later `get` packets use them. The landing spread goes from 4 to 10 cells, the furthest Mother Cuby's loot landed from her cell.

`<v>` is a value that stays the same for the whole raid (25 Mother Cuby, 20 Zenas); its meaning isn't known. It comes from the new `InstanceDefinitionBuilder.WithRaidHudValue`. `raid-mother-cuby.csx` gets `.WithRaidHudValue(25)` and `IsBoss: true` on Mother Cuby. That's a two-line change, kept small because the Cuby script is being rewritten on another branch.

### Not done yet (still open on #3841)
- **Act 6 raids** (Zenas, Erenia): `rdlstf` should replace `rdlst`, `raidf` should replace `raid`, `rdlstv` should answer `rd 6 <leader>`, and `raidfhp`/`raidfmp` should be sent once a second. The packet classes are in the Packets PR. The server still needs to know which raids are Act 6 and needs a second team-window path.
- Members' HP/MP in `raid 3 id.hp.mp`, about once a second, is not sent for the other raids either. `RaidPacket` can't express that list yet.
- The rest of the traced start sequence (`raid 1 0`, `raid 5 0`, `raid 4`) and the end sequence (`raid 2 -1`, `evnt 10 0 -1 -1`).
- Timing that belongs in the scripts: Mother Cuby's items are thrown about 8 s after she dies and the gold piles 2 s after that; Cuby's first-room locker (11 Cubies).

### Tests
- `RaidServiceTests`:
  - each member gets the start banner and the counters, including lives;
  - the boss kill brings the counter to 0 and shows the end banner;
  - each fall costs a life, and standing up doesn't give it back;
  - an arriving player sees the boss bar;
  - the bar follows the boss's HP every second;
  - a fallen boss's bar shows empty once and then stops.
- `ItemThrowServiceTests`: piles fly from the spot to their landing cell as the item lying there, and no `drop` is sent.

Run locally against NosCore.Packets 65.0.0. After merging in the Cuby and Zenas branches: GameObject (3509), PacketHandlers, Instances, Parser, Core, Database and WebApi tests all pass. The end-to-end suite didn't run here because its harness couldn't start the MasterServer locally; CI will run it once the package is out.

### Client check (Mother Cuby raid, one player)
Scene: Tester, a level 40 adventurer, uses the Mother Cuby seal on Jelly Entrance, steps on the raid gate and confirms. The local copy of `raid-mother-cuby.csx` allows a team of 1 (`ForTeams(1, 15)`), so the run needs no other players. Then Tester falls with `$Kill`. "Before" is this PR's base, #3845.

| | before (#3845) | this PR |
|---|---|---|
| raid start | ![before: first room, the Raid team panel shows only the member list](./1-before-start.png) | ![after: MISSION START banner, and the panel adds "To get to the Boss Room: Monsters to hunt 00/11, Levers to operate 00/00" and "Remaining vitality 01/01" with a red heart](./2-after-start.png) |
| after a fall | ![before: revive countdown line, panel unchanged](./3-before-fall.png) | ![after: revive countdown line, the panel now reads "Remaining vitality 00/01" with a grey heart](./4-after-fall.png) |

Server lines seen on the loopback: before, only `rdlst` and `evnt` at the start. After, `raidbf 0 0 25`, then `raidmbf 0 0 0 0 1 1 25` and `raidmbf 11 11 0 0 1 1 25` as the room's locker is set. The fall sends `raidmbf 11 11 0 0 0 1 25`. The boss bar, the end banner and the thrown loot need a full run to Mother Cuby and are not shot here.

### Manual checks
New lines under **Raids** in `documentation/manual-test-plan.md`:
- start banner once per member;
- lives 5/5 → 4/5 on a fall, staying at 4 after the revive;
- Mother Cuby's bar appears, follows her HP, shows empty once, then the boss-defeated banner;
- Glacernon boss loot flies up to 10 cells and can be picked up where it lands.

None of this has been checked in a client yet.

🤖 Generated with [Claude Code](https://claude.com/claude-code)




**Merged with the Cuby and Zenas branches:** both scripts now mark their boss (`IsBoss`) and send their HUD value (25 for Cuby, 20 for Zenas). The test raid summons its boss through the ranking tests' `Spawns`.


---
_Generated by [Claude Code](https://claude.ai/code)_
