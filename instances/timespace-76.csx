// Time-space 76 (TS 78, "La destruction de Chrysos"), laid out from three tries of an official EU trace
// (2026-11-29): two failed (score 2) as the Koaren 314 of the last room fell to its boss, the third cleared it without
// every room explored, every monster killed or every NPC kept (Perfect stamps 000). Between them the tries saw all
// 26 rooms.
// There is no exit: the mission window asks for the 445 and no way out, and its fall ends the run.
// Unknowns:
// - Rooms (4, 3), (4, 6), (5, 3), (5, 6), (5, 7), (6, 3), (6, 7) and (7, 6): none of their monsters was killed in any
//   try, so whether any of them calls another as it falls is not known. Their monsters stand where the first try saw
//   them; the other tries saw them a cell or two away, already wandering.
// - The last room's later monsters (three after the first fight, then the 445, then a 472 twice) came in the same
//   order in all three tries, but neither after the same falls nor after the same time: 31-35 s, 37-43 s, 46-65 s and
//   58-76 s after the talk was closed. They come on fixed timers here, at about the time of the try that cleared it.
//   The four 473s that followed are what a 472 calls with its own skill.
// - The 121s and the 329 fight beside the party; two of the four NPCs fell in the cleared try without failing it.
//   Only the 314 is protected: its fall failed both other tries, about 2 s after its death.
// - The bonus mark (effect 826) was on a different monster in each try; it sits on the one the first try showed.
public class TimeSpace76 : TimeSpaceScript
{
    public TimeSpace76() : base(76, "La destruction de Chrysos")
    {
        Levels(78, 99);
        Start(9, 8);
        Requires(1012, 9);
        Lives(2);
        ProtectNpc();
        Clock(TimeSpan.FromSeconds(1500));
        Objective(ObjectiveKind.KillMonster, 445, 1);
        Draw(1012, 5);
        Draw(1013, 3);
        Draw(2226, 2);
        Special(1312, 1);
        // The trace pays 265.2 a kill (3.4 per level); GoldPerKill takes whole gold.
        GoldPerKill(265);
        Reputation(1170);

        var entrance = Room(4614, 2, 5);
        var firstPath = Room(4606, 3, 5);
        var firstBattle = Room(4605, 4, 5);
        var southBend = Room(4609, 5, 5);
        var southHall = Room(4610, 5, 6);
        var middleHall = Room(4606, 4, 6);
        var westBend = Room(4612, 3, 6);
        var secondBattle = Room(4611, 3, 7);
        var lowerPath = Room(4605, 4, 7);
        var crossroads = Room(4601, 5, 7);
        var southBattle = Room(4625, 5, 8);
        var eastHall = Room(4610, 6, 7);
        var eastCrossroads = Room(4602, 6, 6);
        var farHall = Room(4606, 7, 6);
        var farBattle = Room(4616, 8, 6);
        var thirdBattle = Room(4607, 6, 5);
        var northCrossroads = Room(4620, 6, 4);
        var eastBattle = Room(4624, 7, 4);
        var northHall = Room(4609, 6, 3);
        var northBend = Room(4612, 5, 3);
        var northPath = Room(4610, 5, 4);
        var fourthBattle = Room(4611, 4, 4);
        var upperHall = Room(4608, 4, 3);
        var upperCrossroads = Room(4604, 4, 2);
        var westBattle = Room(4614, 3, 2);
        var lastRoom = Room(2105, 4, 1);

        entrance.Portal(new(17, 8), firstPath, new(0, 8), locked: false);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        firstPath.Portal(new(17, 8), firstBattle, new(0, 8), locked: false);
        firstPath.Portal(new(0, 8), entrance, new(17, 8), locked: false);

        var firstBattleDoors = new[]
        {
            firstBattle.Portal(new(17, 8), southBend, new(0, 8)),
            firstBattle.Portal(new(0, 8), firstPath, new(17, 8))
        };
        firstBattle.Spawn(
            Monster(480).At(13, 9).Bonus().OnDeath(r => r.Spawn(
                Monster(480).At(8, 10).OnDeath(r => r.Spawn(
                    Monster(480).At(3, 9),
                    Monster(481).At(6, 7),
                    Monster(480).At(11, 7))))));
        firstBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(firstBattleDoors)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        southBend.Portal(new(9, 17), southHall, new(8, 0), locked: false);
        southBend.Portal(new(0, 8), firstBattle, new(17, 8), locked: false);

        southHall.Portal(new(8, 0), southBend, new(9, 17), locked: false);
        southHall.Portal(new(0, 8), middleHall, new(17, 8), locked: false);
        southHall.Spawn(Monster(484).At(8, 6), Monster(484).At(5, 6).Bonus(), Monster(470).At(2, 7));

        middleHall.Portal(new(17, 8), southHall, new(0, 8), locked: false);
        middleHall.Portal(new(0, 8), westBend, new(17, 8), locked: false);
        middleHall.Spawn(Monster(472).At(11, 8).Bonus(), Monster(472).At(5, 9));

        westBend.Portal(new(17, 8), middleHall, new(0, 8), locked: false);
        westBend.Portal(new(9, 17), secondBattle, new(8, 0), locked: false);

        var secondBattleDoors = new[]
        {
            secondBattle.Portal(new(8, 0), westBend, new(9, 17)),
            secondBattle.Portal(new(17, 8), lowerPath, new(0, 8))
        };
        secondBattle.Spawn(
            Monster(472).At(8, 10).Bonus().OnDeath(r => r.Spawn(
                Monster(470).At(15, 11).OnDeath(r => r.Spawn(
                    Monster(470).At(9, 3).OnDeath(r => r.Spawn(Monster(470).At(11, 6))))))));
        secondBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(secondBattleDoors)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        lowerPath.Portal(new(17, 8), crossroads, new(0, 8), locked: false);
        lowerPath.Portal(new(0, 8), secondBattle, new(17, 8), locked: false);

        crossroads.Portal(new(17, 8), eastHall, new(0, 8), locked: false);
        crossroads.Portal(new(9, 17), southBattle, new(9, 0), locked: false);
        crossroads.Portal(new(0, 8), lowerPath, new(17, 8), locked: false);
        crossroads.Spawn(Monster(470).At(9, 10), Monster(484).At(5, 8).Bonus());

        // A dead end that shuts the party in until its fight is over, like the other three.
        var southBattleDoor = southBattle.Portal(new(9, 0), crossroads, new(9, 17));
        southBattle.Spawn(
            Monster(479).At(11, 5).OnDeath(r => r.Spawn(Monster(470).At(9, 7))),
            Monster(484).At(11, 5),
            Monster(484).At(7, 6).Bonus().OnDeath(r => r.Spawn(Monster(479).At(8, 10))));
        southBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(southBattleDoor)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        eastHall.Portal(new(8, 0), eastCrossroads, new(9, 17), locked: false);
        eastHall.Portal(new(0, 8), crossroads, new(17, 8), locked: false);
        eastHall.Spawn(Monster(484).At(7, 7).Bonus(), Monster(479).At(3, 8));

        eastCrossroads.Portal(new(8, 0), thirdBattle, new(9, 17), locked: false);
        eastCrossroads.Portal(new(17, 8), farHall, new(0, 8), locked: false);
        eastCrossroads.Portal(new(9, 17), eastHall, new(8, 0), locked: false);

        farHall.Portal(new(17, 8), farBattle, new(0, 8), locked: false);
        farHall.Portal(new(0, 8), eastCrossroads, new(17, 8), locked: false);
        farHall.Spawn(Monster(479).At(10, 8), Monster(480).At(2, 7).Bonus());

        var farBattleDoor = farBattle.Portal(new(0, 8), farHall, new(17, 8));
        farBattle.Spawn(Monster(480).At(1, 10).Bonus());
        farBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(farBattleDoor)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        var thirdBattleDoors = new[]
        {
            thirdBattle.Portal(new(8, 0), northCrossroads, new(9, 17)),
            thirdBattle.Portal(new(9, 17), eastCrossroads, new(8, 0))
        };
        thirdBattle.Spawn(
            Monster(480).At(9, 13).Bonus().OnDeath(r => r.Spawn(Monster(480).At(12, 13))),
            Monster(480).At(8, 7).OnDeath(r => r.Spawn(
                Monster(481).At(10, 10).OnDeath(r => r.Spawn(Monster(480).At(7, 15))))));
        thirdBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(thirdBattleDoors)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        northCrossroads.Portal(new(9, 0), northHall, new(9, 17), locked: false);
        northCrossroads.Portal(new(17, 8), eastBattle, new(0, 8), locked: false);
        northCrossroads.Portal(new(9, 17), thirdBattle, new(8, 0), locked: false);

        var eastBattleDoor = eastBattle.Portal(new(0, 8), northCrossroads, new(17, 8));
        eastBattle.Spawn(
            Monster(480).At(9, 6).OnDeath(r => r.Spawn(
                Monster(481).At(6, 8).Bonus(),
                Monster(480).At(8, 11).OnDeath(r => r.Spawn(
                    Monster(484).At(5, 11).OnDeath(r => r.Spawn(Monster(470).At(3, 7))))))));
        eastBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(eastBattleDoor)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        northHall.Portal(new(9, 17), northCrossroads, new(9, 0), locked: false);
        northHall.Portal(new(0, 8), northBend, new(17, 8), locked: false);
        northHall.Spawn(Monster(470).At(10, 15).Bonus(), Monster(484).At(8, 11));

        northBend.Portal(new(17, 8), northHall, new(0, 8), locked: false);
        northBend.Portal(new(9, 17), northPath, new(8, 0), locked: false);
        northBend.Spawn(Monster(481).At(11, 11).Bonus(), Monster(480).At(8, 8));

        northPath.Portal(new(8, 0), northBend, new(9, 17), locked: false);
        northPath.Portal(new(0, 8), fourthBattle, new(17, 8), locked: false);

        var fourthBattleDoors = new[]
        {
            fourthBattle.Portal(new(8, 0), upperHall, new(9, 17)),
            fourthBattle.Portal(new(17, 8), northPath, new(0, 8))
        };
        fourthBattle.Spawn(
            Monster(472).At(8, 6).Bonus().OnDeath(r => r.Spawn(
                Monster(480).At(9, 9),
                Monster(480).At(13, 6),
                Monster(481).At(17, 9))));
        fourthBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(fourthBattleDoors)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        upperHall.Portal(new(8, 0), upperCrossroads, new(9, 17), locked: false);
        upperHall.Portal(new(9, 17), fourthBattle, new(8, 0), locked: false);
        upperHall.Spawn(Monster(470).At(9, 13), Monster(472).At(7, 9).Bonus());

        upperCrossroads.Portal(new(8, 0), lastRoom, new(24, 43), locked: false);
        upperCrossroads.Portal(new(9, 17), upperHall, new(8, 0), locked: false);
        upperCrossroads.Portal(new(0, 8), westBattle, new(17, 8), locked: false);

        var westBattleDoor = westBattle.Portal(new(17, 8), upperCrossroads, new(0, 8));
        westBattle.Spawn(
            Monster(484).At(13, 10),
            Monster(484).At(8, 10).Bonus().OnDeath(r => r.Spawn(Monster(472).At(10, 8), Monster(484).At(15, 7))));
        westBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(westBattleDoor)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        // The Koarens hold the last room with the party; its way back never opens. The talk calls the first fight,
        // the rest comes on its own, and the 445's fall wins the run.
        lastRoom.Portal(new(24, 43), upperCrossroads, new(8, 0));
        lastRoom.Spawn(
            Npc(121).At(29, 31).Ally(),
            Npc(314).At(26, 32).Ally().Protected(),
            Npc(329).At(23, 32).Ally(),
            Npc(121).At(19, 31).Ally());
        lastRoom.OnEnter(r => r.Dialog(7159))
            .OnDialogClosed(7159, r => r
                .Spawn(
                    Monster(484).At(31, 19).Bonus(),
                    Monster(470).At(24, 25),
                    Monster(484).At(15, 19))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)
                .Say(Game18NConstString.NewGoal)
                .After(TimeSpan.FromSeconds(33), r => r.Spawn(
                    Monster(480).At(14, 22),
                    Monster(481).At(22, 25),
                    Monster(480).At(35, 23)))
                .After(TimeSpan.FromSeconds(38), r => r.Spawn(
                    Monster(445).At(23, 17).OnDeath(r => r
                        .Say(Game18NConstString.QuickMissionComplete)
                        .Say(Game18NConstString.NewGoal)
                        .Succeed())))
                .After(TimeSpan.FromSeconds(51), r => r.Spawn(Monster(472).At(19, 26)))
                .After(TimeSpan.FromSeconds(58), r => r.Spawn(Monster(472).At(28, 26))));
    }
}

return new TimeSpace76();
