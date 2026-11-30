> **Merge order:** stacked on #3842 (ranking). The chain is #3842 → #3843 → #3845 → #3844 → #3846, with the conflicts between them already resolved; GitHub retargets each PR to `master` once the one below it is merged.

Scripts the Zenas raid from a packet trace of a full run (15 players, entry to boss kill in about 3 min 10 s). Refs #3407 (other raids still have no trace).

## The raid as the trace shows it

| | |
|---|---|
| Seal | 5883 Raid Seal of Zenas. Its item data and the `rl`/`rdlst` lines give raid 23, so the definition id is 23 like the other raids' (the seal's raid number). `raidbf`/`raidmbf` carry 20, a different numbering (#3841) |
| Levels | 85-99 (`rdlst 85 99 23 …`) |
| Team | up to 15 (15 members, `raidmbf … 15 15 …`); the minimum of 5 follows the other raids, the trace does not show it |
| Gate | raid portal on map 232 at 103,125 (`gp 103 125 4996 8`) |
| Hall | map 2602, one room; 60-minute clock (`evnt 1 0 36000`) |
| Start | the team is dealt in joining order (leader first) between 90,103 and 245,102: every even member at the west cell, every odd one at the east cell |
| Reward | Simple Raid Box of Zenas (9844), received at the kill (`ivn … 9844`, `RaidBoxReceived`) |
| Afterwards | back on map 232 where they were before entering (108,124 in the trace), about 28 s after the kill |

At entry the hall holds Zenas (2504) at 160,128 (max HP 12,078,540 from `rboss`) and 20 Guardian Knights (2506), 26 Commanders (2507), 23 Mages (2508) and 23 Priests (2509), at the trace's cells.

### Stages (times from entry)

1. **+10 s** `msgi 2201` ZenasFirstTestWillStart.
2. **+30 s, first test**: 42 guards appear, 7 Knights + 7 Commanders + 7 Mages around each start cell; each Knight shouts `sayi … 2202`.
3. **The west pack's 21 guards dead** (the last one fell in the same tick as the portal appeared; 10 of the east pack were still alive): raid portal `gp 91 149 … 8` opens and `msgi 2203` ZenasFirstTestPassed. When one player stepped on it, all 15 players and their partners got a `tp` to 88,175 at once.
4. **30 s after 2203**: Archangel Lucifer (2553) appears at 160,269 with `msgi 2224`.
5. **Lucifer killed**: `out 3` for every guard left in the hall (Zenas stays), his loot is thrown from 160,269, raid portal `gp 233 129` appears, `msgi 2205` ZenasSecondTestPassed. **+5 s**: raid portal `gp 160 247` opens; stepping on it carried the team to 160,217.
6. **30 s after Lucifer, third test**: Priestess Kelly (2550) at 160,217, Priestess Molly (2551) at 160,214, an Initiate (2549) at 160,204 and 7 Crusaders (2505) around them appear. Kelly says `sayi 2206` ProtectMeDuringPrayer and a 60 s red clock starts (`evnt 3 0 600`). The Initiate and Crusaders use skills on the guards; Kelly and Molly do not. A Knight, a Commander and a Mage come from the Crusaders' cells 6 s in and every 8 s after (7 waves; the script uses the trace's cells for each wave). The guards attack Kelly.
7. **The red clock ends**: `evnt 3 1`, `msgi 2207` ZenasAllTestPassed. **+6 s**: raid portal `gp 160 203` opens and carries the team to 159,170, in front of Zenas.
8. **Zenas killed**: the raid ends in success; her loot and 30 piles of 5000 gold are thrown from 160,133.

Loot thrown (one run, each pile one item):
- Lucifer: 2136 ×2, 2035 ×2, 1013 ×3, 2048, 2040, 2043, 2044 ×2, 2036
- Zenas: 13270, 2036 ×2, 2035, 1029 ×2, 2170, 2044, 1092 ×2, 1013, 2048 ×2, 2127, and gold 1046 ×30 of 5000

The Onyx Dragon's Shadows (2371), the Summoned Dark Clones (2112-2115) and 2397 that show up during the run are player summons: each appears right after a player's `guri 31` or `eff_g` at the same cell and dies a second later. They are not part of the raid.

## Client check (raid start, one player)
Scene: Tester, level 90, stands below the Zenas gate at 232 (103,125) with a Zenas seal (5883). The parser input used in the cloud has no `gp` for that gate, so the scene adds the `ScriptedInstance` row by hand. It also makes the map's monsters passive and lets the local copy of `raid-zenas.csx` accept a team of 1. "Before" is this PR's base, #3842.

| before (#3842), using the seal | this PR, using the seal | this PR, after the gate |
|---|---|---|
| ![before: Heaven's Gate, "The raid does not exist."](./1-before-seal.png) | ![after: Heaven's Gate, "You are now the Raid Leader. Invite members." and the Raid team panel](./2-after-seal.png) | ![after: inside the raid map, "Zenas' first test will start shortly."](./3-after-start.png) |

On the loopback, the branch answers the gate's confirm with `at 1 2602 90 103` and a 60-minute clock (`evnt 1 0 35999 36000`). The stages and the boss were not played through.

## Engine changes

- `IInstanceRun.SpawnTeamPortal(room, at, arrival)`: a raid portal (type 8, as in the trace) inside one room. When a player steps on it (`preq`), every player in the room and their team partners are teleported to the arrival cell. `preq` tries it after the time-space exit.
- `InstanceDefinitionBuilder.AlsoStartingAt(x, y)` / `ScriptedInstanceDefinition.StartOf(member)`: the raid deals its members in joining order between the start cells.
- Gate (232, 103,125) → `raid-zenas` in `RaidGateScripts`.

## Tests

- `CsxInstanceScriptTests`: seal/level/box row; start cells; the first test's timing and guards; west pack → portal + Lucifer 30 s later; Lucifer → clear + loot + portal + prayer; prayer clock, 7 waves, end message and last portal; Zenas → loot + success.
- `ScriptedInstanceRunTests`: a team portal is a raid portal back into its room; stepping on it carries everyone in the room and nobody elsewhere; a player on a normal portal carries nobody.
- `RaidServiceTests`: members are dealt between the start cells in joining order.
- Ran `NosCore.Instances.Tests`, `NosCore.GameObject.Tests`, `NosCore.PacketHandlers.Tests` and `NosCore.Parser.Tests`. The end-to-end raid tests were not run.
- Manual checks added to `documentation/manual-test-plan.md` (Raids → Zenas).

## Not in the trace or not done (TODO)

- **Zenas' talks**: `npc_req 3 <Zenas> 9783` right after entry and `9784` when the prayer ends come from the boss. `IInstanceRun.Dialog` sends a player-sourced talk and pauses the clock (time-space behaviour), so they are left out.
- **Shouts**: the Knights' `sayi 2202` on appearing and Kelly's `sayi 2206`. No verb makes a monster or NPC speak.
- **Message type**: the raid's `msgi` lines use type 3 (centre); `Message` always sends type 0.
- **The Second Squad moving**: when the last portal opens, the Initiate and the Crusaders `tp` to cells around 150-159,160-168 in front of Zenas. NPCs cannot be moved yet.
- **Portal at 233,129**: it opens when Lucifer falls but nobody used it, so its destination is unknown and it is not scripted.
- **The `gp` map field**: the trace's raid portals carry 1444 (and the gate 4996). The meaning is unknown; NosCore sends the room's map.
- **Failure**: the trace does not show what happens if Kelly falls, so her death does nothing. The run fails only when the hour runs out.
- **Loot**: the throws replay this one run. One trace cannot tell a fixed list from a random draw.
- **Reputation**: the kill gave +2550 reputation (`sayi … 696 4 2550`); raids give no reputation in NosCore, and one sample does not show how it scales.
- **HUD and ranking**: `raidbf`/`raidmbf`/`rboss` are #3841, `hcscore` is #3840.
- **Timings**: the delays (10 s, 30 s, +30 s, +5 s, +30 s, 6 s + 8 s waves, +6 s) are rounded from the trace. Each was within 0.3 s, except that the first portal's message came 0.7 s after the portal and the prayer's end (`evnt 3 1`) came 61 s after its start.

🤖 Generated with [Claude Code](https://claude.com/claude-code)


<!-- This is an auto-generated comment: release notes by coderabbit.ai -->

<!-- coderabbit-ai-generated:v1 -->

## Summary by CodeRabbit

* **New Features**
  * Added the Zenas raid, including its staged encounters, timed waves, portals, rewards, and success or timeout outcomes.
  * Raid members can now be assigned different starting locations.
  * Team portals carry players in the room, along with teammates who are there, to the portal destination.

* **Documentation**
  * Added the Zenas raid to the manual test plan, with its gate, encounters, rewards, and verification notes.

* **Tests**
  * Added coverage for Zenas raid progression, raid starting positions, and team portal behavior.

<!-- end of auto-generated comment: release notes by coderabbit.ai -->



---
_Generated by [Claude Code](https://claude.ai/code)_
