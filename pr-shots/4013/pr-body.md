> **Merge order:** stacked on #3846 (branch `fix/3841-raid-hud-act6`), at the top of the chain #3842 → #3843 → #3845 → #3844 → #3846. It merges after #3846; CI runs once GitHub retargets it to `master`.

Scripts the Erenia raid from a packet trace of one run (official EU server, 2026-11-30, 15 players, entry to Erenia's death in 3 min 17 s). Refs #3407 (Erenia is listed there as missing).

The trace starts with the team on Hell's Gate 4 next to the raid gate and is moved into the hall at its first second: the clock is full (`evnt 1 0 36000 36000`), the start banner shows (`raidbf 0 0 25`), every monster is at full HP and all 15 players land on one cell. So the whole run is there, from entry to the return. What it cannot tell is listed under **Unknowns** below and at the top of `instances/raid-erenia.csx`.

## The raid as the trace shows it

| | |
|---|---|
| Seal | 5882 Raid Seal of Erenia; its item data and `rdlst` give raid 24, the definition id |
| Levels | 85-99 (`rdlst 85 99 24 …`) |
| Team | 15 members, `raidmbf … 15 15 …`; the minimum of 5 follows the other raids |
| Gate | raid portal on Hell's Gate 4 (236) at 130,117 (`gp 130 117 4996 8`) |
| Hall | map 2605, one room; one-hour clock (`evnt 1 0 36000 36000`) and a red clock started on entry (`evnt 3 0 12000 6000`, stopped when Amon falls) |
| Start | the whole team at 81,107 |
| Team packets | `raid 1 0` comes before the move, as in Zenas, but the team is shown with `rdlst`, `raid 5 0`, `raid 4` and `raid 3`, not the `raidf`/`rdlstf`/`raidfhp` Zenas' trace uses |
| HUD | `raidbf 0 0 25`, `raidmbf 1 1 0 0 15 15 25`: the 1/1 is Erenia herself (1/0 once she falls), so the script sets a locker of 1 on her |
| Reward | Simple Raid Box of Erenia (9845) at the kill (`ivn … 9845`, `RaidBoxReceived`) |
| Afterwards | `raid 2 -1`, `evnt 10`, back on Hell's Gate 4 at 133,119 (beside the gate), 28 s after the kill |

At entry the hall holds Erenia (2514) at 160,129 (max HP 12,078,540 from `rboss`: her 12,000,000 from monster.dat plus the level-93 base), 26 Guardian Knights (2516), 18 Commanders (2517), 16 Mages (2518), 12 Priests (2519), five Broken Seals (2555) and an allied Crusader Commander NPC (2535) at 242,106.

### Stages (times from entry)

1. **+10 s** `msgi 2231` EreniasfirsttestWillStartShortly.
2. **+30 s, first test**: 24 angels (8 Knights, 8 Commanders, 8 Mages) ambush the start cell around 90,103; each Knight shouts `sayi … 2232` ItsAnAmbushSneekyAngels.
3. **All 24 dead** (+36 s): `msgi 2235` YouvepassedEreniasFirstTest…; **+5 s** a raid portal at 90,153 opens and carries the whole team to 85,170.
4. **The five Broken Seals** (77,235 / 234,240 / 205,279 / 201,205 / 116,267) broken: `msgi 2214` (0.4 s after the last); **+10 s** the Guardian Stone (2556) appears at 235,166.
5. **Stone broken**: **+2.6 s** raid portal at 236,169 → 220,128; **+5.6 s** Overseer Amon (2552) at 240,104. The Crusader Commander fights him. **+6 s** a Knight, a Commander and a Mage appear at 242,108 / 243,110 / 245,110.
6. **Amon killed**: `out 3` for every guard left (24), his loot thrown from 241,105, `evnt 3 1` (red clock stopped); **+5.8 s** raid portal at 247,101 → 159,167, before Erenia.
7. **Erenia's kiss** (her skill 1429, `sayi … 2229` HeytakethiskissofdeathMuah): two players are moved alone to 160,217 (each says `sayi … 2237` TheKissOfAGoddessWow) and two Guardian Commanders appear at 159,227 and 169,216 and attack them. A kissed player comes back to 160,165 when their Commander falls, or about 15 s later (that Commander then goes with `out`). Three kisses: 1.9, 19.2 and 35.8 s after her first hit; the third brought four Commanders (two more at 150,216) and no visible teleport.
8. **Erenia killed** (+3 min 17 s): `raidmbf 1 0 …`, `out 3` for what is left, `raidbf 0 1 25`, the box, `hcscore`; 6 s later her loot is thrown from 167,149 and 2 s after that 30 piles of 5000 gold.

Loot thrown (one run, each pile one item):
- Amon: 2035, 2047 ×4, 2039, 2170 ×3, 2040, 2136, 2043, 2044
- Erenia: 13271, 2135 ×2, 2039, 2044, 2043 ×2, 1021, 2048, 1092, 1030, 2035 ×2, 2136, and gold 1046 ×30 of 5000

### The `raidmbf` lives

`raidmbf` went 15 → 14 → 13 → 12 → 11 → 10 → 9. Five of the drops came with `msgi2 777` TeammateDied and a death more in that member's `rdlst` entry. The last (10 → 9) came with `msgi2 862` PlayerLeftTeam2 for a member who had never fallen and left the hall (`out 1`). So a member leaving the raid under way costs the team a life too; the engine now counts it.

### Not raid monsters

The trace's `in 3` + `die 3 <id> 3 <id>` bursts are player summons, not waves: 29 meteors (2352/2353, race 8) of a player's Meteor Storm (1331) around 234,238, each casting its explosion (1336/1337) on the monsters and then dying; Onyx Dragon's Shadows (2371) after a player's `guri 31`; Mini-Infernos (2104) and 3098, partner summons that attacked Erenia.

## Client check (raid start, one player)
Scene: Tester, level 90, stands below the Erenia gate at 236 (130,117) with an Erenia seal (5882). The parser input used in the cloud has no `gp` for that gate, so the scene adds the `ScriptedInstance` row by hand. It also makes the map's monsters passive and lets the local copy of `raid-erenia.csx` accept a team of 1. "Before" is this PR's base, #3846.

| before (#3846), using the seal | this PR, using the seal | this PR, after the gate |
|---|---|---|
| ![before: Hell's Gate, "The raid does not exist."](./1-before-seal.png) | ![after: Hell's Gate, "You are now the Raid Leader. Invite members." and the Raid team panel](./2-after-seal.png) | ![after: inside the raid map, "Erenia's first test will start shortly.", a green bar with a 20-minute countdown, and the panel's "Monsters to hunt 00/01"](./3-after-start.png) |

On the loopback, the branch answers the gate's confirm with `raid 1 0`, then `at 1 2605 81 107`, `raidbf 0 0 25`, `evnt 1 0 35999 36000`, `evnt 3 0 12000 12000` and `raidmbf 1 1 0 0 1 1 25`. As `InAct6(raidfPackets: false)` asks, the team packets are `raid`/`rdlst`, not `raidf`/`rdlstf`. The stages and the boss were not played through.

## Engine changes

- `IInstanceRun.TeleportRandomPlayers(room, count, to)`: moves that many of the room's standing players, at random, alone (no partners), to a cell. Erenia's kiss.
- `InstanceDefinitionBuilder.InAct6(raidfPackets: false)` / `ScriptedInstanceDefinition.UsesRaidfPackets`: `IsAct6` now only means "close the team window before the move"; the `raidf`/`rdlstf`/`raidfhp`/`raidfmp` variants follow `UsesRaidfPackets` (true by default, so Zenas is unchanged).
- `RaidService`: a member who leaves or disconnects from a raid under way costs the team a life, and every member inside gets the new `raidmbf`.
- Gate (236, 130,117) → `raid-erenia` in `RaidGateScripts`.

## Tests

- `CsxInstanceScriptTests` (from the trace): seal/level/box row; one start cell, Act 6 with ordinary team packets, HUD value 25, map 2605; hall contents, clocks and locker, the ambush at +30 s; all 24 ambushers → message + portal 5 s later; the five seals → message + stone 10 s later; stone → portal, Amon and his guards; Amon → dismissals, loot, red clock stopped, portal; the kiss (two players, two Commanders, return when both fall or after 15 s, every 17 s, four Commanders from the third); Erenia → hall cleared, loot, success.
- `ScriptedInstanceRunTests`: a random teleport moves only as many standing players as asked and never a fallen one.
- `RaidServiceTests` (SpecLight): an Act 6 raid can keep the ordinary team packets; leaving or disconnecting from a raid under way costs a life.
- Ran `NosCore.Instances.Tests` (370 passed), `NosCore.GameObject.Tests` (3548 passed) and `NosCore.Parser.Tests` (495 passed). The end-to-end raid tests were not run.
- Manual checks added to `documentation/manual-test-plan.md` (Raids → Erenia).

## Unknowns

- **What calls the kiss**: three kisses at 96 %, 55 % and 13 % of her HP, 17.3 and 16.6 s apart, the first 1.9 s after her first hit. The script kisses 2 s after her first hit and every 17 s; HP thresholds fit the trace as well.
- **Who is kissed**: two players each time, at random as far as the trace tells. Each came back alone when their own Commander fell or after 15 s; the script brings back everyone within 12 cells of 160,217 once both Commanders of that kiss fell or after 15 s.
- **The third kiss**: four Commanders and no teleport seen.
- **The red clock**: `evnt 3 0 12000 6000`; the script starts a 20-minute room clock and sends 12000 twice. What the 6000 means and what happens when it runs out are not in the trace (Amon fell after 2 min 23 s), so it ends nothing.
- **Amon's guards**: whether they come from his skill or from the raid; the script summons them 6 s after him.
- **raid vs raidf**: whether the raid or the players' faction picks `raid`/`rdlst` (Erenia) over `raidf`/`rdlstf` (Zenas).
- **Leaving**: whether the member who cost the 10th life left on purpose or lost connection; `msgi2 862` PlayerLeftTeam2 is what the team saw, NosCore still says PlayerHasLeftTeam.
- **Shouts and talks**: Erenia's 2229, the kissed players' 2237 and the Knights' 2232 are `sayi` from a monster or a player; no verb sends them. The `msgi` lines are type 3; `Message` sends type 0 (as for Zenas).
- **`msgi 0 509`** right after the kill, and the reputation the winners got (`sayi … 696 4 2550`, `fd`): not sent.
- **Loot**: the throws replay this one run, thrown at the kill (the trace threw Erenia's 6 s after it).
- After the return the capturing player went on to Cylloan (228) on their own (`u_i` + `delay` + `c_map 0 228`); that is not part of the raid.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

