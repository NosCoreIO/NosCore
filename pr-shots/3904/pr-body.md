Part of #3469 / #3473 / #3662.

What a time-space sends when a player dies, when a protected NPC falls and when a run fails, plus how the running score works in a party run, matched to packet traces of time-spaces 13 and 69 to 78 (partly played in a party of three).

## 1. A death inside a run
The fallen player gets, in order: `stat` with the emptied bars, `rnsc` reset to 0, `msgi` `YouCanBeRevivedMoreTime` with the revivals left, and `eff_ob` with the death effect (4269). The revival question (`dlgi` `MissionContinue…`) follows a couple of seconds later.

- The mission window (`minfo`) is **not** sent again, and the next one still shows the time-space's lives. NosCore used to send it again with one life fewer. Now it keeps `Lives`, and the count left goes in `YouCanBeRevivedMoreTime` only (`IInstanceRunHost.LivesLeft` becomes `MissionLives`).
- `eff_ob` is now sent. The question waits 2 s, checked on the one-second tick, so it arrives 2 to 3 s after the death. If the player is no longer down by then, it is not sent.
- After the player answers: `tp`, `revive`, `stat` at half HP/MP. That flow is unchanged.

## 2. The running score is each player's own
- A party member's kills never move another player's `rnsc`.
- A cleared room scores for every player in it, whoever made the last kill (+50 each).
- A fall resets only the fallen player's score, but the whole room receives the `rnsc 0`; each survivor's next point carries on from their own score.

So `ScriptedInstanceRun.Score` becomes `ScoreOf(characterId)`:
- `MonsterKilledAsync` takes the `scorer`: the killer, or the owner of the pet, partner or summon that made the kill (`TimeSpaceProgressHandler.ScorerOf`).
- `rnsc` goes to that player alone.
- A cleared room adds its points to every player in the room.
- `ResetScoreAsync` zeroes the fallen player's score and sends `rnsc 0` to the room.
- The clear's `score` points come from the player's own score.

## 3. A protected NPC's fall
The failed score (`score 2`) comes about two seconds after the fall. Time-space 13 sends `QuickMissionFailed` before it; time-space 76 sends the score alone.
- **The delay is the engine's.** The run now fails 1.5 s after the fall, checked on the one-second tick, so between 1.5 and 2.5 s.
- **The line is the time-space's.** `WithNpcToProtect(announcesFall: true)` / `ProtectNpc(announcesFall: true)` sends it. Time-space 13 sets it; it is off by default. A run whose protected NPC has fallen can no longer be won while the failure waits.

## 4. Time-outs and other failures
A failure (time-out or NPC loss) sends the failed `score`, then puts card 61 "Waiting Time for Mission" on the player (one second), then from the second failure of that time-space the `LoserModeAvailable` line with the failure count, then `DignityReduced` (the level, capped at 50).

- `TimeSpaceFailedHandler` now applies card 61 first (a new `CardTrigger.MissionEnded`, set by the parser on card 61; **data has to be re-parsed**). It then sends the Loser Mode line, then takes the dignity. Before, the dignity came first and card 61 was never applied.
- The count, −50, and the reset of the count on any clear were already right.
- NPC losses count toward Loser Mode like time-outs do.
- Card 61 also follows every successful clear. That is not added here; see Unknowns.

## 5. A full bag at the clear
A full bag still opens the chest and shows the repay window; the items arrive by parcel with `NewParcelArrived2`, and there is no `infoi`. Master already does this (`ItemDeliveryService`); a new spec pins it.

## How this fits with #3858
#3858 (clear bonus) computes `TimeSpaceClearPoints.Total(run.Score, Perfect(run), run.PercentOfClockLeft)`. Here, `run.Score` no longer exists. Whichever of the two lands second needs one line in `SendScoreAsync`:

```csharp
var total = TimeSpaceClearPoints.Total(run.ScoreOf(character.CharacterId), Perfect(run), run.PercentOfClockLeft);
```

## Client check (time-space 1, Tester killed with `$Kill`)
| master | this branch, right after the death | this branch, 3 s later |
|---|---|---|
| ![master: the revival question is already open at the death, and the mission window reads Remaining HP 1/0 with no heart](./1-master-death.png) | ![branch: "You can be revived 1 more times." with no question yet, and the mission window still reads Remaining HP 1/1 with a heart](./2-branch-death.png) | ![branch: the revival question "Mission will be continued here" now open, window still 1/1 with a heart](./3-branch-ask.png) |

Server lines seen on the loopback at the death:
- master: `msgi` 53 (1 revival left), `stat` 0 HP, `dlgi` revival question and the mission window again with one life fewer, all in the same second.
- branch: `stat` 0 HP, `rnsc 0`, `msgi` 53, `eff_ob` 4269, then the `dlgi` question 3 s later; no `minfo`.

The `eff_ob` line came out as `eff_ob  -1 -1 0 4269`, with an empty first field; worth a look against the trace.

This branch has no migration for the new `CardTrigger.MissionEnded` value (it is a Postgres enum), so the servers refuse to start on it and `NosCore.Database.Tests` is red. The branch shots used a local migration that was not pushed.

## Tests
- `TimeSpaceLivesTests.AFallIsShownInOrder`: stat, the revivals left (2 of three lives), eff_ob 4269 in order; `rnsc 0` to the room; no question at 1 s, the question at 2 s. The existing revival specs now wait for the question.
- `TimeSpaceMissionWindowTests`: a death sends no window, a later entry still shows the full lives; a protected NPC's fall leaves the run going at 1 s and fails it at 2 s, with the failed score alone by default and with `QuickMissionFailed` first when announced.
- `ScriptedInstanceRunTests`: a party member's kill scores for them alone while the room clear scores for both; a fall resets only the fallen player's score and tells the room; the existing score specs now name the scorer.
- `TimeSpaceLoserModeTests.AFailureShowsTheWaitingTimeThenLoserModeThenTheDignityAsync`: card 61 before anything else, then Loser Mode, then the dignity (50 → 0).
- `TimeSpaceRewardServiceTests.AFullBagStillShowsTheChestAndSendsTheItemsOn`.
- `documentation/manual-test-plan.md`: new section "Time-space deaths, protected NPCs and time-outs".

## Unknowns
- **Lives in a party:** whether a party member's death uses up the shared count is not shown. Lives stay shared, as before.
- **Group scaling** (monsters, gold, experience for three players): not covered.
- **Who scores a room clear when not in the room:** players elsewhere get nothing here.
- **The marked-kill chain**: still counted per run, not per player.
- **`revive`'s third field:** varies between 1 and 2 with no visible cause, so NosCore still sends 0.
- **Lives running out** (`score 3`): not covered.
- **Card 61 on a successful clear**: not added yet.
- **Other time-spaces' protected-NPC line:** unknown, so they stay silent, like 76.

---
_Generated by [Claude Code](https://claude.ai/code)_
