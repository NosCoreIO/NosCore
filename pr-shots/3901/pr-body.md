Part of #3532.

Matches the event schedules and the announcements around them to packet traces of a player who stays out of the events. This covers the schedule, the countdowns, the sign-up questions and the end of the sign-up. Nothing that happens inside an event is changed.

The mini-game raid sign-ups (Sheep Farm, Dodge Meteor, Bushi King Defence) are not part of this PR: they wait for #3902, which implements the games behind them.

## Instant Combat
- **Every hour** (`world.yml` said every 2 hours). Some traces show it every 2 hours at even hours only, so the interval may vary with in-game event periods. To go back, set `Every: 02:00:00` on the `InstantCombat` entry of `configuration/world.yml`.
- **Sign-up length:** the sign-up closes (`esf 4`) **29 s** after "An Instant Combat has started". It was 30 s.
- **Reminders:** "An Instant Combat has started" is shown again at **7, 14 and 21 s**, never at 28 s.
- **Who is asked:** the question (`qnamli 1 #guri^506 379`) and the reminders now go only to players on a world map. A player inside a time-space gets the start line once (`msgi 1 378`), with no question and no reminder. They still get `esf 4`.

## Icebreaker
- **Schedule:** the next Icebreaker counts from the end of the previous one. It used to run every hour at :30. New config setting `Gap: 00:40:15`.
  - When nobody joins, "Icebreaker time has elapsed" (`msgi 1 368`) comes 9 s after the start, and the next one starts 40 min 24 s after that start.
  - When a run was actually played, the next one comes later, which fits the time the run took.
  - The first one starts 40 min 15 s after the world server does.
- **Brackets:** they rotate 1-25, 20-40, 35-55, 50-70, 65-85, 80-99, as before.
- **Notifications only:** every Icebreaker line now comes only as a notification (`msgi 1`): the countdown `msgi 1 363 9 <361|362> <n> <min> <max>`, "Icebreaker has started" (`364`) and "time has elapsed" (`368`). NosCore also used to send a chat copy (`msgi 0`).
- **Nobody joins:** the sign-up lasts **9 s** (was 10 s). When nobody has joined, `msgi 1 368` is sent to everyone; it used to be silent.
- **Fee:** the 80-99 question asks **20 000 gold** (`qnamli 2 #guri^501 365 4 20000`). The other brackets keep 500.

## Rainbow Battle
The countdown now comes first, then the sign-up on the hour (odd hours, as configured).
- **Countdown:** "The Rainbow Battle is starting" in 5 min, 1 min, 30 s and 10 s (`msgi 1/0 2391 10 <361|362> <n>`), only to players on a world map.
- **On the hour:** "You can sign up for the Rainbow Battle now!" (`msgi 1 2389`, notification only) and `qnamli 8 #guri^503 2390`. The question also reaches players inside a time-space; signing up still needs a world map.
- **End of the sign-up:** after **29 s**, `esf 0` goes to whoever did not sign up. The "The Rainbow Battle is starting" broadcast at launch is gone.
- `$Event RainbowBattle` opens the 29 s sign-up straight away (was a 10 s sign-up).

## Client check: `$Event RainbowBattle`

Tester (GM) types `$Event RainbowBattle` on Chicken Farm Path; both shots are 1.5 s later.

| master | this branch |
|---|---|
| ![master: centre line and notification read The Rainbow Battle will start in 10 second(s)!](./1-master-rainbow-signup.png) | ![branch: no centre line, the notification reads You can sign up for the Rainbow Battle now!](./2-branch-rainbow-signup.png) |

What the client received, read from the loopback:
- master: `msgi 0/1 2389`, `qnamli 8 #guri^503 2390`, then `msgi 0/1 1161 4 10` ("will start in 10 second(s)"), which replaces the sign-up line on screen. No `esf` within 45 s.
- branch: `msgi 1 2389` (notification only), `qnamli 8 #guri^503 2390`, then `esf 0` once the sign-up closes.

The Instant Combat and Icebreaker changes are not shot here.

## Engine
- `EventSchedule`:
  - Handles `Gap` events through the new `IEventService.FreeSince`.
  - Starts events that share a slot together (the Instant Combat and Rainbow Battle countdowns arrive together). It used to start them one second apart.
  - Re-checks at least once a minute, so a run that ends while the schedule is waiting is seen.

## Tests
- `EventScheduleTests`: `AnEventAfterAGapCountsFromThePreviousEnd`.
- `IceBreakerServiceTests`: `TheFirstCountdownIsForLevelsOneToTwentyFiveAsANotificationOnly`, `NobodySigningUpEndsTheIcebreakerNineSecondsAfterItsStart`, `TheTopBracketAsksTwentyThousandGold`.
- `InstantCombatServiceTests`: `ThePlayerInsideATimeSpaceSeesTheStartButIsNotAsked`, `TheStartIsShownAgainAtSevenFourteenAndTwentyOneSeconds`.
- `RainbowBattleServiceTests`: `TheCountdownSaysTheBattleIsStartingOnWorldMapsOnly`, `TheSignUpAsksEveryoneAndClosesAfter29Seconds`.
- `documentation/manual-test-plan.md`: updated the Instant Combat, Icebreaker and Rainbow Battle checks.

## Unknowns
- **Instant Combat interval:** hourly or every 2 hours, see above.
- **Icebreaker:** the fee of every bracket but 80-99; what happens when exactly one player joins; when a played run "ends" for the schedule (NosCore counts from the run's end).
- **Rainbow Battle:** the level needed for the question; what a player who signs up sees after the sign-up closes.
- **Asgobas' Instant Combat** (`msgi 1/0 2546 10 361 5` countdown, then `msgi 1 2545` and `qnamli 51 #guri^596 2547`, then `esf 4` 29 s later): not added here.

## Follow-up
- `esf` values (`0` closes the Rainbow Battle sign-up, `4` the Instant Combat one) are raw bytes: NosCore.Packets 66.0.0 has no enum for `EsfPacket.Value`. That belongs in the next Packets release.

https://claude.ai/code/session_01CUfJ48vrH4P3EQfYF8hTo1

---
_Generated by [Claude Code](https://claude.ai/code)_
