Checked the travel at the end of an official EU trace (2026-11-29, 22:05-22:40) against master, and fixed three differences. Related: #3699 (packet sequences), #3371 (the Act 5 ship, built before any trace of it).

## What differed, and what changed

**The Mortaz Desert ship (n_run 5011)**

The trace (lines 430770-432718):

- `n_run 5011` was refused with `msgi 0 1305` (ShipHasNotReturnedYet) at 22:16:01 and again at 22:17:35. Nothing about the player changed between those tries and the next one (no item, no gold, no quest step).
- At 22:18:45 boarding worked. The player got `at <me> 148 24 34`, `c_map 0 155 1`, then `msgi 0 1593 4 1` (ShipLeaveInMinutes, 1).
- Then came 1594, 1595 and 1596, then `msgi 0 1325` at 22:19:59 and the landing at 170 (127, 47).

Master instead:

- let anyone board at any time for a ship every two minutes;
- sent no minutes-left line on boarding;
- placed passengers at (30..35, 22..31);
- sent `c_map 0 148`.

Now:

- Boarding is open only in the two minutes before a departure, and departures are on five-minute marks. Outside that window the player gets `msgi 0 1305` and stays ashore.
- The player who boards is told the whole minutes left, as `msgi 0 1593 4 <n>`.
- The deck spot is (22..24, 34), where the trace showed the two passengers.
- Scripted instance rooms can now be shown under another map id (`WithMapRoom(grid, shownMapId, ...)` and `MapInstance.ShownMapId`). The ship's deck sends `c_map 0 155` while it is still built on grid 148.

**Amulet of Return after a shared point of return**

Earlier in the same trace, the amulet used from NosVille led back to a point in Act 1. At 22:13:26 the player took a team mate's shared point on Dragon Cavern Path (`msgi 0 1508`). After that:

- In NosVille and on map 128, the amulet was answered `sayi 1 <me> 10 1303` (CanNotBeUsedHere) five times.
- On the ship it got the same answer.
- From the Mortaz Desert Port it showed `rp 2567 16 4` and worked.

So a character holds one point of return, and the new one replaced the Act 1 point. Master kept one point per group, so the Act 1 point would still have worked from NosVille. Now:

- Saving a point, or taking a shared one, replaces the character's single point of return. The existing row is rewritten, because the save only upserts rows.
- If the amulet's point is in another group, the amulet says 1303. With no point at all it still says NoReturnPoint, which this trace does not show.

**Daily quest asked again the same day (n_run 65)**

After quest 5514 was done, `n_run 65` at Volcano Gate (NPC 1065) was answered `sayi 1 <me> 10 2002` (DailyQuestAlredyCompleted, yellow) at lines 433404-433409. Master went through AddQuestAsync and sent `msgi 0 1671`. The dialog-offer button now sends the trace's line. Non-daily quests are unchanged.

## Client check: boarding the Mortaz Desert ship

A copy of the harbour sailor (Isalin) stands beside Tester on Chicken Farm Path; Tester takes "Go to Mortaz Desert Harbour", then "Yes, I want to go on board." (`n_run 5011`). Times are UTC, departures are on five-minute marks.

| master, 16:04 | this branch, 16:06:36 | this branch, 16:18:38 |
|---|---|---|
| ![master: boards at once onto the deck, map named Ship, no minutes line](./1-master-boards-any-time.png) | ![branch: outside the window, The ship hasn't returned yet. and Tester stays ashore](./2-branch-refused-outside-window.png) | ![branch: inside the window, on the deck with The ship will leave in 1 minutes.](./3-branch-boards-in-window.png) |

- master: `at 1 148 33 30`, `c_map 0 148 1`, no minutes line.
- branch at 16:06:36: `msgi 0 1305`, Tester stays on map 2550.
- branch at 16:18:38: `at 1 148 24 34`, `c_map 0 155 1`, `msgi 0 1593 4 1`. A run at 16:14:02 boarded too, with no minutes line (58 s left, 0 whole minutes).

On the branch the map name box at the top right reads "Map" instead of "Ship", since the client is now told map 155. The amulet and the daily quest parts are not shot.

## Already matching master
- The Wing of Return: the dialog (1813), choice 2, `delay 5000 7`, the `guri 5` bar, then landing in NosVille (1, 82, 112).
- `n_run 5` + `script 0 21 380`, answered with `qnpc`, `msgi 0 998` and `sayi 998`.
- `n_run 3000` at NPC 1065 opens dialog 507. This comes from the qstnpc row `1065 0 23 22 90 179` and the npctalk 507 `n_run 3001 23`.
- The first `n_run 65` hands out 5514.
- `n_run 5012` (170 to 145 (51, 41)) comes from the teleporter rows the parser takes from captures.
- `rl` from a player who is not in a raid is answered `rl 0 <teams>`.

## Left to other PRs
- The reply line when a point of return is shared (`msgi 0 1508` goes to the one who accepts): #3884.
- The Act 5 landing spot moving to a table: #3899. It does not conflict with the values here.

## Unknowns
- **Ship schedule:** the trace shows one sailing. It bounds the boarding window to between 1m15s and 2m25s before departure, and shows that no ship sailed between 22:16:01 and 22:20:00. The two minutes and the five-minute period are the simplest values that fit; neither is pinned. What a boarder is told with less than a minute left is not seen.
- **Map shown under another id:** the same thing happens on Dragon Cavern Path (`at <me> 2553`, `c_map 0 2567`). That map is a base map reached by portals, so it would need a shown id on base maps as well. That is not done here.
- **Raid recruitment:** `qnamli2 100 #rl 1646 <11|13> <vnum> <leader>` (PlayerSearchingMembersForRaidX) is broadcast every one to two minutes. The trace shows neither what triggers it nor what the 11 and 13 argument types mean, so NosCore still does not send it.
- **Raid list:** the traced `rl` sub-packet has an 11th field (`30.-10.99.<name>.89.13.2.0.8.30.65`) that NosCore.Packets' `ServerRlSubPacket` does not have. Its meaning is unknown, so the list is unchanged.

## Tests
- `Act5ShipServiceTests`: boarding 1m15s before a sailing gives the minutes line with 1; tries 2m25s and 3m59s before get 1305 and launch no ship; a dead player cannot board; leaving the ship while ashore does nothing.
- `CsxInstanceScriptTests`: the deck is shown as 155.
- `ReturnPointTests`, `ReturnItemHandlerTests`: a point in another group replaces the last one, and the amulet says 1303 when its point is out of reach.
- `DialogQuestOfferHandlerTests`: asking again the same day gets a yellow 2002 and no quest.
- GameObject.Tests 3640/3640, Instances.Tests 463/463, PacketHandlers PJoin/GameStart 35/35 passed locally.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

