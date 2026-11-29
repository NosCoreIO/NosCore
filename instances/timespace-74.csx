// Time-space 74 (TS 76, "Qui est l'ennemi ?"), laid out from an official EU trace (2026-11-29). The party saw all
// 30 rooms but left monsters standing (score Perfect stamps 010), so what is below is what that run showed.
// Unknowns:
// - Rooms (3, 2), (3, 3), (3, 4), (4, 2), (4, 4), (5, 0), (5, 1), (6, 1), (6, 2), (6, 4), (7, 3) and (4, 1):
//   none of their monsters was killed, so whether any of them calls another as it falls is not known.
// - Room (5, 3) held two 473s already at 62% HP when the capturing player first walked in, after the rest of the
//   party had been through; 473s are otherwise what a 472 calls with its skill, so the room is left empty.
// - Room (4, 0): the 472 there called four 473s with its own skill (monster AI, not the script). Each of the room's
//   first four falls brought one more monster, whatever fell; here they come one after the other from its 480.
// - The door from (4, 1) to the last room was shut on the first visit and open, with ADoorHasOpened, on the next one,
//   right after the lever room (7, 1) was cleared; it opens with that room's clear here.
// - The bonus mark (effect 826) sits on the monster the trace first showed it on.
public class TimeSpace74 : TimeSpaceScript
{
    public TimeSpace74() : base(74, "Qui est l'ennemi ?")
    {
        Levels(76, 99);
        Start(9, 14);
        Requires(1012, 9);
        Lives(2);
        Clock(TimeSpan.FromSeconds(2100));
        Draw(1012, 5);
        Draw(1013, 3);
        Draw(2261, 2);
        // The trace pays 258.4 a kill (3.4 per level); GoldPerKill takes whole gold.
        GoldPerKill(258);
        Reputation(760);

        var entrance = Room(4664, 5, 11);
        var corridor = Room(4664, 5, 10);
        var firstTalk = Room(4664, 5, 9);
        var passage = Room(4664, 5, 8);
        var firstBattle = Room(4664, 5, 7);
        var secondBattle = Room(4664, 5, 6);
        var secondTalk = Room(4664, 5, 5);
        var southHub = Room(4665, 5, 4);
        var westBend = Room(4670, 4, 4);
        var westHall = Room(4666, 3, 4);
        var westCorridor = Room(4664, 3, 3);
        var westCorner = Room(4667, 3, 2);
        var northWestHall = Room(4663, 4, 2);
        var middleHub = Room(4665, 5, 2);
        var eastHall = Room(4663, 6, 2);
        var eastCorner = Room(4668, 7, 2);
        var eastCorridor = Room(4664, 7, 3);
        var eastBend = Room(4669, 7, 4);
        var southEastBend = Room(4670, 6, 4);
        var holdout = Room(4673, 6, 3);
        var thirdTalk = Room(4671, 4, 3);
        var lowerPassage = Room(4664, 5, 3);
        var northHub = Room(4665, 5, 1);
        var gate = Room(4672, 5, 0);
        var westBattle = Room(4663, 4, 0);
        var fourthTalk = Room(4663, 6, 0);
        var lastHall = Room(4663, 4, 1);
        var leverHall = Room(4663, 6, 1);
        var leverRoom = Room(4663, 7, 1);
        var lastRoom = Room(4663, 3, 1);

        entrance.Portal(new(15, 2), corridor, new(14, 43), locked: false);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        corridor.Portal(new(15, 2), firstTalk, new(14, 43), locked: false);
        corridor.Portal(new(14, 43), entrance, new(15, 2), locked: false);

        var firstTalkDoors = new[]
        {
            firstTalk.Portal(new(15, 2), passage, new(14, 43)),
            firstTalk.Portal(new(14, 43), corridor, new(15, 2))
        };
        firstTalk.OnEnter(r => r.Dialog(7143))
            .OnDialogClosed(7143, r => r
                .Spawn(
                    Monster(479).At(13, 29).OnDeath(r => r.Spawn(
                        Monster(485).At(13, 18).OnDeath(r => r.Spawn(
                            Monster(485).At(15, 21).OnDeath(r => r.Spawn(Monster(479).At(19, 20))))))),
                    Monster(485).At(11, 20).Bonus().OnDeath(r => r.Spawn(Monster(485).At(17, 24))))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(firstTalkDoors)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        passage.Portal(new(15, 2), firstBattle, new(14, 43), locked: false);
        passage.Portal(new(14, 43), firstTalk, new(15, 2), locked: false);

        var firstBattleDoors = new[]
        {
            firstBattle.Portal(new(15, 2), secondBattle, new(14, 43)),
            firstBattle.Portal(new(14, 43), passage, new(15, 2))
        };
        firstBattle.Spawn(
            Monster(479).At(16, 20).Bonus(),
            Monster(479).At(13, 29),
            Monster(480).At(10, 25).OnDeath(r => r.Spawn(
                Monster(479).At(9, 19).OnDeath(r => r.Spawn(Monster(480).At(15, 16))),
                Monster(480).At(18, 28))));
        firstBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(firstBattleDoors)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        var secondBattleDoors = new[]
        {
            secondBattle.Portal(new(15, 2), secondTalk, new(14, 43)),
            secondBattle.Portal(new(14, 43), firstBattle, new(15, 2))
        };
        secondBattle.Spawn(
            Monster(480).At(17, 25).Bonus().OnDeath(r => r.Spawn(
                Monster(480).At(11, 24).OnDeath(r => r.Spawn(
                    Monster(479).At(12, 16).OnDeath(r => r.Spawn(Monster(479).At(19, 18))),
                    Monster(479).At(15, 21).OnDeath(r => r.Spawn(Monster(480).At(18, 31))))),
                Monster(480).At(13, 30))));
        secondBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(secondBattleDoors)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        var secondTalkDoors = new[]
        {
            secondTalk.Portal(new(15, 2), southHub, new(29, 44)),
            secondTalk.Portal(new(14, 43), secondBattle, new(15, 2))
        };
        secondTalk.OnEnter(r => r.Dialog(7144))
            .OnDialogClosed(7144, r => r
                .Spawn(
                    Monster(479).At(19, 25),
                    Monster(485).At(16, 19).OnDeath(r => r.Spawn(
                        Monster(485).At(14, 28).OnDeath(r => r.Spawn(
                            Monster(479).At(10, 22).OnDeath(r => r.Spawn(Monster(485).At(20, 20))),
                            Monster(485).At(10, 31))))),
                    Monster(479).At(11, 17).Bonus())
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(secondTalkDoors)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        southHub.Portal(new(18, 2), lowerPassage, new(14, 43), locked: false);
        southHub.Portal(new(44, 27), southEastBend, new(2, 21), locked: false);
        southHub.Portal(new(29, 44), secondTalk, new(15, 2), locked: false);
        southHub.Portal(new(2, 27), westBend, new(43, 26), locked: false);

        westBend.Portal(new(24, 2), thirdTalk, new(16, 43), locked: false);
        westBend.Portal(new(43, 26), southHub, new(2, 27), locked: false);
        westBend.Portal(new(2, 21), westHall, new(43, 25), locked: false);
        westBend.Spawn(Monster(480).At(31, 25).Bonus(), Monster(472).At(19, 23));

        westHall.Portal(new(15, 2), westCorridor, new(14, 43), locked: false);
        westHall.Portal(new(43, 25), westBend, new(2, 21), locked: false);
        westHall.Spawn(Monster(480).At(31, 21), Monster(480).At(19, 12), Monster(480).At(17, 27).Bonus());

        westCorridor.Portal(new(15, 2), westCorner, new(15, 43), locked: false);
        westCorridor.Portal(new(14, 43), westHall, new(15, 2), locked: false);
        westCorridor.Spawn(Monster(479).At(19, 20), Monster(480).At(16, 36).Bonus(), Monster(479).At(11, 29));

        westCorner.Portal(new(37, 14), northWestHall, new(2, 15), locked: false);
        westCorner.Portal(new(15, 43), westCorridor, new(15, 2), locked: false);
        westCorner.Spawn(Monster(479).At(25, 18), Monster(479).At(20, 21).Bonus(), Monster(479).At(17, 36), Monster(479).At(12, 24));

        northWestHall.Portal(new(43, 15), middleHub, new(2, 27), locked: false);
        northWestHall.Portal(new(2, 15), westCorner, new(37, 14), locked: false);
        northWestHall.Spawn(
            Monster(480).At(31, 10),
            Monster(479).At(27, 19).Bonus(),
            Monster(479).At(19, 15),
            Monster(480).At(19, 9),
            Monster(480).At(11, 17));

        middleHub.Portal(new(18, 2), northHub, new(29, 44), locked: false);
        middleHub.Portal(new(44, 27), eastHall, new(2, 15), locked: false);
        middleHub.Portal(new(29, 44), lowerPassage, new(15, 2), locked: false);
        middleHub.Portal(new(2, 27), northWestHall, new(43, 15), locked: false);

        eastHall.Portal(new(43, 15), eastCorner, new(2, 15), locked: false);
        eastHall.Portal(new(2, 15), middleHub, new(44, 27), locked: false);
        eastHall.Spawn(Monster(479).At(33, 16).Bonus(), Monster(479).At(20, 11), Monster(480).At(12, 16));

        eastCorner.Portal(new(30, 37), eastCorridor, new(15, 2), locked: false);
        eastCorner.Portal(new(2, 15), eastHall, new(43, 15), locked: false);

        eastCorridor.Portal(new(15, 2), eastCorner, new(30, 37), locked: false);
        eastCorridor.Portal(new(14, 43), eastBend, new(25, 2), locked: false);
        eastCorridor.Spawn(Monster(479).At(17, 20), Monster(480).At(11, 11), Monster(479).At(9, 33).Bonus());

        eastBend.Portal(new(25, 2), eastCorridor, new(14, 43), locked: false);
        eastBend.Portal(new(2, 31), southEastBend, new(43, 26), locked: false);

        southEastBend.Portal(new(24, 2), holdout, new(21, 43), locked: false);
        southEastBend.Portal(new(43, 26), eastBend, new(2, 31), locked: false);
        southEastBend.Portal(new(2, 21), southHub, new(44, 27), locked: false);
        southEastBend.Spawn(Monster(480).At(21, 16).Bonus(), Monster(472).At(19, 21));

        // A 200 s red clock; the 473s come in pairs at the same cell every 30 s.
        var thirtySeconds = TimeSpan.FromSeconds(30);
        var holdoutDoor = holdout.Portal(new(21, 43), southEastBend, new(24, 2));
        holdout.OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(200)))
            .Every(thirtySeconds, r => r
                .Spawn(Monster(473).At(27, 29).Count(2))
                .Say(Game18NConstString.EnemiesReinforcements), times: 7)
            .Every(thirtySeconds, r => r.Spawn(Monster(473).At(22, 24)), from: TimeSpan.FromSeconds(120), times: 3)
            .Every(thirtySeconds, r => r.Spawn(Monster(472).At(22, 34)), from: TimeSpan.FromSeconds(180), times: 1)
            .OnClockOut(r => r
                .Unlock(holdoutDoor)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete)
                .Dismiss());

        var thirdTalkDoor = thirdTalk.Portal(new(16, 43), westBend, new(24, 2));
        thirdTalk.OnEnter(r => r.Dialog(7145))
            .OnDialogClosed(7145, r => r
                .Spawn(
                    Monster(485).At(23, 28),
                    Monster(485).At(23, 21).Bonus(),
                    Monster(485).At(15, 20).OnDeath(r => r.Spawn(Monster(472).At(17, 23))))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(thirdTalkDoor)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        lowerPassage.Portal(new(15, 2), middleHub, new(29, 44), locked: false);
        lowerPassage.Portal(new(14, 43), southHub, new(18, 2), locked: false);

        northHub.Portal(new(18, 2), gate, new(22, 40), locked: false);
        northHub.Portal(new(44, 27), leverHall, new(2, 15), locked: false);
        northHub.Portal(new(29, 44), middleHub, new(18, 2), locked: false);
        northHub.Portal(new(2, 27), lastHall, new(43, 15), locked: false);
        northHub.Spawn(Monster(480).At(35, 25), Monster(480).At(23, 25), Monster(480).At(19, 23).Bonus(), Monster(480).At(11, 21));

        // Both side doors open as the room is first entered.
        var gateDoors = new[]
        {
            gate.Portal(new(43, 21), fourthTalk, new(2, 15)),
            gate.Portal(new(2, 16), westBattle, new(43, 15))
        };
        gate.Portal(new(22, 40), northHub, new(18, 2), locked: false);
        gate.Spawn(Monster(479).At(24, 33), Monster(480).At(24, 21).Bonus(), Monster(480).At(10, 20));
        gate.OnEnter(r => r.Unlock(gateDoors).Say(Game18NConstString.ADoorHasOpened));

        var westBattleDoor = westBattle.Portal(new(43, 15), gate, new(2, 16));
        westBattle.Spawn(
            Monster(472).At(17, 18).Bonus(),
            Monster(480).At(10, 11).OnDeath(r => r.Spawn(
                Monster(480).At(31, 18).OnDeath(r => r.Spawn(
                    Monster(480).At(34, 10).OnDeath(r => r.Spawn(
                        Monster(480).At(12, 19).OnDeath(r => r.Spawn(Monster(472).At(22, 12))))))))));
        westBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(westBattleDoor)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        var fourthTalkDoor = fourthTalk.Portal(new(2, 15), gate, new(43, 21));
        fourthTalk.OnEnter(r => r.Dialog(7146))
            .OnDialogClosed(7146, r => r
                .Spawn(
                    Monster(485).At(21, 17).Bonus().OnDeath(r => r.Spawn(Monster(472).At(29, 14))),
                    Monster(485).At(20, 11).OnDeath(r => r.Spawn(Monster(485).At(27, 17))),
                    Monster(485).At(12, 14))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(fourthTalkDoor)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        lastHall.Portal(new(43, 15), northHub, new(2, 27), locked: false);
        var lastHallDoor = lastHall.Portal(new(2, 15), lastRoom, new(43, 15));
        lastHall.Spawn(Monster(480).At(32, 18).Bonus(), Monster(472).At(23, 16), Monster(480).At(18, 22));

        var leverHallDoor = leverHall.Portal(new(43, 15), leverRoom, new(2, 15));
        leverHall.Portal(new(2, 15), northHub, new(44, 27), locked: false);
        leverHall.Spawn(Monster(479).At(24, 21).Bonus(), Monster(472).At(22, 12), Monster(479).At(9, 13));
        leverHall.OnEnter(r => r.Unlock(leverHallDoor).Say(Game18NConstString.ADoorHasOpened));

        // The lever calls the room's fight; clearing it opens the way back and the door to the last room.
        var leverRoomDoor = leverRoom.Portal(new(2, 15), leverHall, new(43, 15));
        leverRoom.Lever(new(20, 15))
            .OnUse(r => r
                .Spawn(
                    Monster(480).At(31, 10),
                    Monster(480).At(17, 11).Bonus().OnDeath(r => r.Spawn(Monster(480).At(20, 21))),
                    Monster(480).At(13, 18).OnDeath(r => r.Spawn(Monster(472).At(26, 17))))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES));
        leverRoom.OnCleared(r => r
            .Unlock(leverRoomDoor, lastHallDoor)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.QuickMissionComplete));

        // Its way back never opens; clearing it opens the exit and brings the closing talk.
        lastRoom.Portal(new(43, 15), lastHall, new(2, 15));
        var exit = lastRoom.Exit(new(2, 15));
        lastRoom.Spawn(
            Monster(485).At(28, 13).Bonus().OnDeath(r => r.Spawn(Monster(485).At(15, 13))),
            Monster(472).At(23, 16).OnDeath(r => r.Spawn(
                Monster(485).At(16, 18).OnDeath(r => r.Spawn(Monster(485).At(19, 13))))));
        lastRoom.OnCleared(r => r
            .Unlock(exit)
            .Say(Game18NConstString.ADoorHasOpened)
            .Dialog(7147));
    }
}

return new TimeSpace74();
