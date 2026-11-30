Part of #3841. **Stacks on #3844** (base `fix/3839-raid-hud`), so this diff only shows the new work. It uses NosCore.Packets 65.0.0 (released, with NosCoreIO/NosCore.Packets#695).

Everything below follows the Mother Cuby and Zenas raid packet captures.

### Packets side (added to NosCore.Packets#695)
- `raid 3 <id>.<hp%>.<mp%> …` is a new shape under the `raid` header: `RaidMemberStatsPacket`, with `RaidMemberStatSubPacket` for each member.
- `RaidPacket.Value` becomes an optional `long?`, because `raid 4` has no value.

### What a raid now sends
**Members' HP and MP, about once a second**
- Ordinary raids send `raid 3 1000001.100.100 1000002.74.64 …`. Act 6 raids send `raidfhp 3 <id>.<hp%> …` followed by `raidfmp 3 <id>.<mp%> …`.
- Every team member is listed, in joining order. In the Cuby capture the order matches the team's `raid 0` list.
- The percentages are rounded down. Over the Zenas capture, the recording player's `stat` lines always match the floor (for example 44.67 % shows as 44).
- These packets go to every member inside the raid, on each run tick. The first one goes with the start HUD.
- They keep going after the win until the member is sent back. In Cuby the last `raid 3` comes right before `raid 2 -1`, about 28 s after `raidbf 0 1`, and Zenas behaves the same way.
- The run gets a new host hook, `HudTickAsync`, which keeps ticking after the run ends. `TickAsync` stops at the end.

**Start sequence.** A member's first room gets, in order, the banner and counters from #3844, then:

| | Cuby (ordinary) | Zenas (Act 6) |
|---|---|---|
| before the move in | — | `raidf 1 0` |
| on arrival, after `raidbf 0 0` / `evnt 1` / `raidmbf` | `raid 1 0`, `rdlst`, `raid 5 0`, `raid 4`, `raid 3 …` | `rdlstf`, `raidf 5 0`, `raidf 4`, `raidfhp 3 …`, `raidfmp 3 …` |

Cuby capture: `raidbf 0 0 25`, `evnt 1 0 24000 24000`, `raidmbf 11 11 3 3 9 9 25`, `raid 1 0`, (`gidx` lines), `rdlst …`, `raid 5 0`, `raid 4`, `raid 3 …`. Zenas capture: `raidf 1 0` comes just before `c_map 0 <map> 0` and `mapout`. After arrival it has `raidbf 0 0 20`, `evnt 1 0 36000 36000`, `raidmbf 1 1 0 0 15 15 20`, `rdlstf …`, `raidf 5 0`, `raidf 4`, `raidfhp 3 …`, `raidfmp 3 …`.

**End sequence**
- The win no longer breaks up the team at once. Each member leaves the team as they're sent back. They get `raid 2 -1` (Act 6: `raidf 2 -1`) and then `evnt 10 0 -1 -1`, right before the map change.
- Both captures show exactly these two lines, with no `raid 1 0`, immediately before `c_map … 0`.
- Once no team member is left inside, any remaining member is taken out of the team the usual way.
- Leaving, being kicked or disbanding before or during the raid still sends `raid 1 0` and `raid 2 -1` as before.

**Act 6 raids**
- A raid definition opts in with `InstanceDefinitionBuilder.InAct6()`, which sets `ScriptedInstanceDefinition.IsAct6`.
- Such a raid uses `rdlstf` for the team window and `raidf` for the team state: on creating or joining the team (`raidf 2 <leader>`, `raidf 1 1`), on leader change, on leaving, at the start and at the end. It sends `raidfhp`/`raidfmp` for HP and MP.
- `raid-zenas.csx` now sets `.InAct6()`.

### What the captures don't show (left open on #3841)
- **`rdlstv`**: it is sent in reply to `rd 6 <leaderName>`, when an outsider views a listed team from the board. NosCore's client `RdPacket` reads its second field as a character id, so it can't read a name. This needs a client-packet change in NosCore.Packets first. NosCore also has no view-team feature for ordinary raids, and the captures don't show what an ordinary raid answers to `rd 6`.
- **Vantage**:
  - The Cuby capture is the leader's view and the Zenas capture is a joining member's. So the Act 6 `raidf 1 0` coming before the move, and the ordinary `raid 1 0` coming on arrival, may depend on the player's role rather than the raid's family. This PR follows each capture for its family.
  - On joining, Zenas shows `rdlstf`, `raidf 1 1`, `raidf 2 <leader>`. NosCore keeps its existing order (`2`, `1 1`, then the window), since only Act 6 has a capture of a join.
- **Recipients**: each capture shows only what one player received, so "to every member" for the stats and the end lines is inferred.
- **`raid 0 <id> <id> …`**: the team list sent alongside `rdlst` while the team forms. It isn't sent here and has no packet shape yet.
- **Return delay**: members are sent back about 28 s after the win, in both raids. #3845 sets the raids' return delay to 30 s; the end-of-raid tests here now wait those 30 s.
- What drives `raidmbf`'s second counter is still unknown, as noted in #3844.

### Tests
`RaidServiceTests`:
- entering the raid shows `raid 1 0`, `rdlst`, `raid 5 0`, `raid 4` and `raid 3`, in that order;
- every second each member sees every member's HP and MP in percent, in team order;
- the HP and MP stay shown after the win;
- the win alone doesn't break up the team;
- being sent back ends with `raid 2 -1` and `evnt 10 0 -1 -1`, and the member is out of the raid and the team;
- an Act 6 team uses `raidf` and `rdlstf`, and never `rdlst`;
- entering an Act 6 raid starts with `raidf 1 0` and ends with `rdlstf`, `raidf 5 0`, `raidf 4`, `raidfhp` and `raidfmp`, and no `raid` packet at all;
- the end of an Act 6 raid sends `raidf 2 -1` and `evnt 10 0 -1 -1`.

`KillingTheBossRewardsEveryMember` no longer expects the team to be dissolved on the kill itself.

Run locally against NosCore.Packets 65.0.0, after merging in #3844: GameObject (3517), PacketHandlers, Instances, Parser, Core, Database, Persistence and WebApi tests all pass. The end-to-end suite wasn't run.

### Client check (Mother Cuby raid, one player)
This is the same one-player scene as #3844: Mother Cuby's seal, the gate, a local copy of the script allowing a team of 1, then `$Kill`. "Before" is this PR's base, #3844.

| before (#3844), after the fall | this PR, after the fall |
|---|---|
| ![before: the revive countdown is showing, and Tester's HP and MP bars in the Raid team panel are still full](./1-before-fall.png) | ![after: the revive countdown is showing, and Tester's bars in the panel are empty](./2-after-fall.png) |

![close-up of the two panels: on the left Tester's bars are full with "Remaining vitality 00/01"; on the right they are empty](./3-panels-closeup.png)

Server lines seen on the loopback:
- At the start: `raid 1 0`, `rdlst`, `raid 5 0` and `raid 4` follow `raidbf 0 0 25` / `raidmbf`.
- Once a second: `raid 3 1.<hp>.<mp>`. After the fall it reads `raid 3 1.0.0`.

The Act 6 (`raidf`) and end sequences are not shot here.

### Manual checks
New lines under **Raids** in `documentation/manual-test-plan.md`: the members' HP/MP bars, and the HUD clearing as each member is sent back. None of this has been checked in a client yet.

---
_Generated by [Claude Code](https://claude.ai/code)_
