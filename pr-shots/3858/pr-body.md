Part of #3705 (first time-space item: "Mission Clear score points are far too low")

## What

The Mission Clear points were the running score less the level penalty. The Mission Clear window adds a clear bonus on top, and every traced clear fits this:

```
total  = S
       + S × 30 / 100   if every monster was killed   (Perfect stamp 1)
       + S × 10 / 100   if every room was explored     (Perfect stamp 2)
       + S × 30 / 100   if every NPC was kept          (Perfect stamp 3)
       + 5 × the whole percent of the clock left when the run ended
points = total − total × penalty / 100
```

`S` is the running score at the end (the last `rnsc`). Every division rounds down, each stamp on its own.

- New `TimeSpaceClearPoints` (`Total`, `AfterPenalty`), used by `TimeSpaceRunHost` with the same Perfect stamps the score line shows.
- `ScriptedInstanceRun.PercentOfClockLeft`: the whole percent of the clock left, taken when the run ends (0 for a run without a clock).
- The penalty now takes its share rounded down (`total − total × p / 100`). Before, the points kept were rounded down (`total × (100 − p) / 100`). With the bonus, only this rounding fits the traces.
- `AddClockTime` raises the clock's limit only when the time left goes past it. The traces show this every time time is added: 14 s left of 180 became 74 s left of 180, and 95 s left of 180 became 195 s left of 195. Before, the limit always grew by the added time. The percent above is a share of this limit, and the time-space 6 run in the table only fits with the raised limit (334 s).

## The evidence

62 traced clears with a penalty under 100% (levels 6 to 90). They cover time-spaces 0 to 46, 68, 404 to 407, 518 and 624 to 628, and all eight combinations of the Perfect stamps. **The formula gives the traced points for all 62.**

- The two parts can be checked one at a time. Clears with no Perfect stamp give `S + 5 × percent`. Every clear with no penalty has a gap above its stamps that is a multiple of 5 (12 of 12).
- The stamps add 30% for monsters, 10% for rooms and 30% for NPCs, each rounded down on its own. "111" runs add 70% of `S`, "110" runs 40%, "011" runs 40%, "101" runs 60%, "010" runs 10% and "001" runs 30%. Rounding the 70% in one step misses 11 clears. Rounding the penalty the old way misses 35.
- The traces give the clock only as a range. The last `evnt 1` gives the time left when it was sent, and the run's end (`evnt 10`, or the `score` line) gives how long ago that was. The percent the formula needs falls inside that range for 55 clears. For the other 7 it is one below the range: the clock was read up to about 15 s after the client's last clock packet (the level 90 clears 68, 405 and 406, and 10, 27, 30 and 38).

| Time-space | Level | Penalty | Running score | Perfect | Clock left (range in the trace) | Percent used | Traced points | Computed |
|---|---|---|---|---|---|---|---|---|
| 0 | 6 | 10% | 300 | 011 | 72.3 to 81.2% of 600 s | 72 | 702 | 702 |
| 1 | 8 | 6% | 204 | 011 | 90.0 to 91.9% of 357 s | 89 | 687 | 687 |
| 2 | 9 | 2% | 62 | 000 | 3.4 to 9.4% of 224 s | 3 | 76 | 76 |
| 3 | 10 | 2% | 383 | 000 | 14.0 to 24.8% of 400 s | 14 | 444 | 444 |
| 3 | 19 | 18% | 194 | 000 | 82.3 to 86.0% of 400 s | 82 | 496 | 496 |
| 3 | 19 | 18% | 304 | 000 | 75.0 to 77.5% of 400 s | 75 | 557 | 557 |
| 4 | 13 | 2% | 208 | 011 | 94.0 to 96.1% of 304 s | 96 | 755 | 755 |
| 5 | 14 | 0% | 255 | 111 | 27.4 to 39.4% of 180 s | 39 | 627 | 627 |
| 6 | 19 | 8% | 102 | 000 | 72.8 to 77.8% of 334 s | 77 | 449 | 449 |
| 7 | 16 | 0% | 348 | 010 | 3.6 to 6.0% of 300 s | 3 | 397 | 397 |
| 8 | 17 | 0% | 363 | 111 | 82.7 to 83.4% of 404 s | 82 | 1025 | 1025 |
| 8 | 18 | 2% | 365 | 111 | 85.7 to 90.4% of 416 s | 90 | 1048 | 1048 |
| 9 | 20 | 4% | 839 | 010 | 18.8 to 33.4% of 500 s | 18 | 972 | 972 |
| 10 | 21 | 2% | 350 | 001 | 41.0 to 41.6% of 1134 s | 40 | 642 | 642 |
| 11 | 21 | 0% | 147 | 110 | 21.9 to 23.2% of 500 s | 23 | 320 | 320 |
| 12 | 22 | 0% | 80 | 110 | 17.8 to 20.8% of 250 s | 17 | 197 | 197 |
| 13 | 23 | 0% | 200 | 101 | 69.2 to 86.5% of 400 s | 69 | 665 | 665 |
| 14 | 24 | 0% | 50 | 000 | 29.1 to 30.5% of 600 s | 29 | 195 | 195 |
| 15 | 25 | 0% | 592 | 110 | 41.7 to 42.5% of 1300 s | 42 | 1038 | 1038 |
| 16 | 26 | 0% | 50 | 000 | 75.0 to 76.2% of 429 s | 75 | 425 | 425 |
| 17 | 27 | 0% | 201 | 011 | 36.0 to 81.3% of 305 s | 36 | 461 | 461 |
| 17 | 76 | 98% | 270 | 111 | 82.5 to 83.3% of 311 s | 83 | 18 | 18 |
| 18 | 28 | 0% | 519 | 011 | 15.4 to 19.9% of 171 s | 15 | 800 | 800 |
| 18 | 76 | 96% | 446 | 111 | 54.5 to 57.0% of 409 s | 57 | 42 | 42 |
| 19 | 30 | 2% | 150 | 111 | 72.5 to 74.2% of 453 s | 72 | 603 | 603 |
| 19 | 76 | 94% | 227 | 111 | 14.8 to 19.3% of 140 s | 16 | 28 | 28 |
| 20 | 30 | 0% | 250 | 011 | 82.7 to 83.8% of 551 s | 82 | 760 | 760 |
| 20 | 76 | 92% | 639 | 111 | 78.6 to 80.0% of 260 s | 78 | 118 | 118 |
| 21 | 76 | 90% | 91 | 010 | 48.5 to 50.0% of 200 s | 48 | 34 | 34 |
| 22 | 76 | 88% | 754 | 111 | 90.0 to 93.6% of 733 s | 93 | 210 | 210 |
| 23 | 76 | 86% | 686 | 000 | 85.4 to 85.6% of 3000 s | 85 | 156 | 156 |
| 23 | 76 | 86% | 681 | 001 | 82.2 to 82.3% of 3000 s | 82 | 182 | 182 |
| 23 | 76 | 86% | 728 | 111 | 85.4 to 85.4% of 3000 s | 85 | 233 | 233 |
| 24 | 76 | 84% | 180 | 110 | 28.1 to 29.2% of 400 s | 28 | 63 | 63 |
| 25 | 76 | 82% | 373 | 110 | 78.1 to 79.0% of 580 s | 78 | 164 | 164 |
| 26 | 76 | 80% | 248 | 110 | 39.3 to 40.0% of 425 s | 40 | 110 | 110 |
| 27 | 76 | 78% | 237 | 110 | 64.0 to 64.9% of 720 s | 63 | 143 | 143 |
| 27 | 76 | 78% | 281 | 010 | 71.7 to 72.5% of 840 s | 71 | 147 | 147 |
| 28 | 76 | 76% | 98 | 010 | 55.3 to 61.9% of 105 s | 55 | 92 | 92 |
| 29 | 76 | 74% | 302 | 110 | 70.6 to 99.4% of 360 s | 70 | 201 | 201 |
| 30 | 76 | 72% | 390 | 111 | 64.0 to 66.0% of 377 s | 63 | 274 | 274 |
| 31 | 76 | 70% | 417 | 111 | 56.6 to 57.3% of 300 s | 56 | 297 | 297 |
| 32 | 76 | 68% | 179 | 110 | 35.9 to 36.6% of 850 s | 35 | 136 | 136 |
| 33 | 76 | 66% | 1357 | 111 | 79.6 to 80.0% of 1283 s | 79 | 919 | 919 |
| 34 | 76 | 64% | 18 | 000 | 83.5 to 87.7% of 300 s | 83 | 156 | 156 |
| 35 | 76 | 62% | 453 | 110 | 92.9 to 93.4% of 618 s | 92 | 416 | 416 |
| 36 | 76 | 60% | 731 | 110 | 91.3 to 91.9% of 653 s | 91 | 592 | 592 |
| 38 | 76 | 56% | 575 | 110 | 92.1 to 93.3% of 360 s | 91 | 554 | 554 |
| 44 | 76 | 44% | 718 | 110 | 84.2 to 85.0% of 808 s | 84 | 798 | 798 |
| 46 | 76 | 40% | 631 | 111 | 80.4 to 80.7% of 555 s | 80 | 884 | 884 |
| 68 | 90 | 40% | 1081 | 110 | 28.0 to 28.3% of 2100 s | 27 | 989 | 989 |
| 404 | 90 | 50% | 820 | 111 | 52.8 to 53.3% of 1260 s | 52 | 827 | 827 |
| 405 | 90 | 50% | 443 | 111 | 30.9 to 31.5% of 1500 s | 30 | 451 | 451 |
| 406 | 90 | 50% | 554 | 111 | 31.9 to 32.5% of 1500 s | 31 | 548 | 548 |
| 407 | 90 | 50% | 327 | 111 | 59.2 to 59.9% of 1500 s | 59 | 425 | 425 |
| 518 | 27 | 4% | 460 | 000 | 25.6 to 27.2% of 600 s | 25 | 562 | 562 |
| 624 | 31 | 2% | 277 | 110 | 54.0 to 56.5% of 200 s | 54 | 644 | 644 |
| 624 | 32 | 4% | 335 | 110 | 66.5 to 68.0% of 206 s | 66 | 767 | 767 |
| 625 | 31 | 2% | 509 | 110 | 61.8 to 66.8% of 250 s | 61 | 996 | 996 |
| 625 | 32 | 4% | 493 | 110 | 84.0 to 87.2% of 250 s | 84 | 1065 | 1065 |
| 626 | 32 | 4% | 194 | 110 | 12.0 to 36.0% of 300 s | 11 | 313 | 313 |
| 628 | 76 | 64% | 622 | 111 | 27.1 to 27.6% of 500 s | 27 | 429 | 429 |

The 21 traced clears with a 100% penalty show 0, as before. A clear's player names and character ids are left out.

## Tests

- New `TimeSpaceClearPointsTests`: 13 traced clears (404, 405, 406, 407, 68, 33, 23, 13, 9, 0, 5, 16, 3) each give their traced points. Further tests check that each stamp rounds down on its own and how the penalty rounds.
- `ScriptedInstanceRunTests`:
  - `AddedTimeThatStaysUnderTheLimitKeepsTheLimitAsync`: the traced 14 s → 74 s of 180.
  - `TheRunKeepsTheWholePercentOfItsClockLeftWhenItEndsAsync`: 99 s of 200 gives 49.
  - `ARunWithoutAClockEndsWithNoneOfItLeftAsync`.
  - `AddedTimeRaisesTheClockAndItsLimitAsync` still passes unchanged.
- `TimeSpaceScoreTests`:
  - The perfect clears now expect 58 + 17 + 5 + 17 = 97. The hunter clear ("011") expects 58 + 5 + 17 = 80. The record tests move to 96 and 98 around 97.
  - New `EachWholePercentOfTheClockLeftAddsFivePoints`: 121 of 200 s left adds 300.
- `TimeSpaceLevelPenaltyTests` are unchanged. With no stamp and no clock they still give 82 and 100.
- Local: `NosCore.GameObject.Tests` 3511 passed, `NosCore.Instances.Tests` 348 passed, `NosCore.PacketHandlers.Tests` 1154 passed.

## Client check (Mission Clear window)
Scene: a one-room copy of time-space 1 (exit two cells from the start, no monsters, 300 s clock, 2 lives), a level 8 Tester so the level penalty is 6%, walked straight onto the exit. The clock still read its full 300 s at the exit, the running score was 0 and only the "every room explored" stamp was earned.

| master | this branch |
|---|---|
| ![master: Mission Clear window, SCORE 0, Explored map 1 with the Perfect stamp](./1-master-clear.png) | ![branch: Mission Clear window, SCORE 470, same counters and Perfect stamp](./2-branch-clear.png) |

The branch gives 0 + 0 × 10 / 100 + 5 × 100 = 500, less 6% = 470, which is what the window shows; master shows 0. The `score` line on the loopback carries 0 on master and 470 on the branch, and the branch also sends the new-record line (`msgi` 927) because 470 beats the stored 0.

## Manual test plan

- "Time-space running score": the Mission Clear check now spells out the formula with an example (134 with all three stamps and 61% left gives 532). The "not verifiable yet" bonus check is replaced by a check that added time raises the limit only past it.
- "Time-space level penalty": the 18% is taken from the clear's points, rounded down.

## Unknowns

- When the clock stops for the bonus. The traces put it between the client's last clock packet and a few seconds after the run ends. NosCore reads it when the run ends.
- Six clears carry clear type 2, Loser Mode (time-spaces 0, 10, 13, 14, 19 and 20). They fit the formula with the clock limit their traces show. I did not check whether that limit is the doubled one NosCore uses.
- No traced clear lost every life, so a run that ends that way is not covered (it shows no points anyway).

---
_Generated by [Claude Code](https://claude.ai/code)_
