public class TimeSpace68 : TimeSpaceScript
{
    public TimeSpace68() : base(68, LanguageKey.TIMESPACE_68_TITLE)
    {
        Levels(70, 99);
        Start(14, 12);
        Requires(1012, 6);
        Lives(3);
        Clock(TimeSpan.FromSeconds(2100));
        Objective(ObjectiveKind.Conversation, 7119, 1);
        Draw(1016, 1);
        Draw(1012, 5);
        Draw(1013, 3);
        Special(1313, 1);
        GoldPerKill(238);
        Reputation(1050);

        var entrance = Room(4630, 0, 6);
        var hall = Room(4630, 1, 6);
        var crossroads = Room(4640, 2, 6);
        var northHall = Room(4639, 2, 5);
        var firstHoldout = Room(4630, 1, 5);
        var southHall = Room(4636, 2, 7);
        var firstLever = Room(4630, 1, 7);
        var northWay = Room(4635, 3, 5);
        var bend = Room(4633, 3, 6);
        var junction = Room(4632, 4, 6);
        var southWay = Room(4636, 4, 7);
        var firstBattle = Room(4630, 3, 7);
        var climb = Room(4634, 4, 5);
        var gallery = Room(4630, 5, 5);
        var turn = Room(4636, 6, 5);
        var upperHall = Room(4635, 6, 4);
        var upperGallery = Room(4630, 5, 4);
        var upperBend = Room(4633, 4, 4);
        var corner = Room(4634, 4, 3);
        var secondBattle = Room(4630, 5, 3);
        var thirdBattle = Room(4630, 6, 3);
        var northCrossroads = Room(4640, 7, 3);
        var topHall = Room(4635, 7, 2);
        var sideRoom = Room(4630, 6, 2);
        var secondHoldout = Room(4630, 5, 2);
        var fourthBattle = Room(4631, 7, 4);
        var eastBend = Room(4633, 7, 5);
        var eastHall = Room(4635, 8, 5);
        var eastTurn = Room(4636, 8, 6);
        var descent = Room(4639, 7, 6);
        var landing = Room(4630, 6, 6);
        var fifthBattle = Room(4630, 5, 6);
        var secondLever = Room(4631, 7, 7);
        var lowerTurn = Room(4636, 7, 8);
        var lowerBend = Room(4633, 6, 8);
        var lowerHall = Room(4635, 6, 7);
        var lowerClimb = Room(4634, 5, 7);
        var thirdLever = Room(4631, 5, 8);
        var lastBend = Room(4633, 5, 9);
        var lastBattle = Room(4635, 6, 9);
        var office = Room(4674, 6, 10);

        entrance.Connect(new(42, 14), hall, new(4, 14), locked: false);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        hall.Connect(new(42, 14), crossroads, new(4, 21), locked: false);

        crossroads.Connect(new(25, 4), northHall, new(22, 38), locked: false);
        crossroads.Connect(new(22, 41), southHall, new(24, 4), locked: false);
        crossroads.Spawn(Monster(484).At(24, 23).Level(68).Bonus(), Monster(476).At(24, 14));
        crossroads.OnKills(1, r => r.Spawn(Monster(476).At(15, 23)))
            .OnKills(2, r => r.Spawn(Monster(476).At(22, 33)));

        northHall.Connect(new(41, 19), northWay, new(4, 15), locked: false);
        var (_, firstHoldoutDoor) = northHall.Connect(new(4, 18), firstHoldout, new(42, 14), locked: false, backLocked: true);

        firstHoldout.OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(200)))
            .Every(TimeSpan.FromSeconds(30), r => r
                .Spawn(Monster(175).At(20, 17).Count(2))
                .Say(Game18NConstString.EnemiesReinforcements), times: 7)
            .Every(TimeSpan.FromSeconds(30), r => r.Spawn(Monster(177).Anywhere().Count(2)),
                from: TimeSpan.FromSeconds(60), times: 3)
            .Every(TimeSpan.FromSeconds(30), r => r.Spawn(Monster(476).At(24, 16)),
                from: TimeSpan.FromSeconds(120), times: 3)
            .OnClockOut(r => r
                .OpenDoor(firstHoldoutDoor)
                .Say(Game18NConstString.QuickMissionComplete)
                .Dismiss()
                .Say(Game18NConstString.NewGoal));

        var (_, firstLeverDoor) = southHall.Connect(new(4, 29), firstLever, new(42, 14), locked: false, backLocked: true);
        southHall.Spawn(
            Monster(484).At(27, 24),
            Monster(476).At(23, 15),
            Monster(476).At(15, 22).Bonus());

        firstLever.Spawn(Monster(476).At(21, 8), Monster(476).At(9, 14).Bonus());
        firstLever.OnKills(1, r => r.Spawn(Monster(476).At(23, 20)))
            .OnKills(2, r => r.Spawn(Monster(484).At(19, 14), Monster(476).At(32, 15)));
        firstLever.Lever(new(27, 16))
            .OnUse(r => r
                .OpenDoor(firstLeverDoor)
                .Say(Game18NConstString.NewGoal));

        northWay.Connect(new(29, 35), bend, new(15, 4), locked: false);
        northWay.Spawn(
            Monster(177).At(26, 27),
            Monster(177).At(19, 18).Bonus(),
            Monster(177).At(10, 14));
        northWay.OnKills(2, r => r.Spawn(Monster(177).At(26, 20)));

        bend.Connect(new(41, 25), junction, new(4, 26), locked: false);
        bend.Spawn(Monster(177).At(19, 14).Bonus(), Monster(177).At(19, 26));
        bend.OnKills(1, r => r.Spawn(Monster(177).At(30, 28)));

        junction.Connect(new(20, 4), climb, new(15, 41), locked: false);
        var (_, fifthBattleWest) = junction.Connect(new(42, 26), fifthBattle, new(4, 14), locked: false, backLocked: true);
        junction.Connect(new(24, 42), southWay, new(24, 4), locked: false);

        var (_, firstBattleDoor) = southWay.Connect(new(4, 29), firstBattle, new(42, 14), locked: false, backLocked: true);
        southWay.Spawn(
            Monster(177).At(22, 25),
            Monster(470).At(21, 13).Bonus(),
            Monster(476).At(17, 28));

        firstBattle.Spawn(Monster(177).At(25, 15), Monster(177).At(18, 11).Bonus());
        firstBattle.OnKills(2, r => r.Spawn(Monster(177).At(23, 9)))
            .OnKills(3, r => r.Spawn(Monster(177).At(19, 20), Monster(484).At(22, 13).Level(68), Monster(177).At(31, 17)))
            .OnKills(5, r => r.Spawn(Monster(484).At(11, 11)))
            .OnKills(6, r => r.Spawn(Monster(484).At(25, 20)))
            .OnKills(7, r => r.Spawn(Monster(484).At(15, 17).Level(68)));
        firstBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(firstBattleDoor)
                .Say(Game18NConstString.QuickMissionComplete));

        climb.Connect(new(35, 16), gallery, new(4, 14), locked: false);
        climb.Spawn(
            Monster(484).At(30, 18),
            Monster(177).At(18, 23),
            Monster(484).At(13, 34).Bonus());

        gallery.Connect(new(42, 14), turn, new(4, 29), locked: false);
        gallery.Spawn(
            Monster(177).At(27, 11).Bonus(),
            Monster(484).At(17, 19),
            Monster(177).At(9, 14));
        gallery.OnKills(2, r => r.Spawn(Monster(177).At(32, 16)));

        turn.Connect(new(24, 4), upperHall, new(29, 35), locked: false);

        upperHall.Connect(new(4, 15), upperGallery, new(42, 14), locked: false);
        upperHall.Spawn(
            Monster(476).At(29, 32).Bonus(),
            Monster(177).At(21, 24),
            Monster(476).At(14, 11));

        upperGallery.Connect(new(4, 14), upperBend, new(41, 25), locked: false);
        upperGallery.Spawn(
            Monster(177).At(30, 20),
            Monster(476).At(29, 12).Bonus(),
            Monster(476).At(17, 17),
            Monster(177).At(10, 9));

        upperBend.Connect(new(15, 4), corner, new(15, 41), locked: false);

        var (_, secondBattleWest) = corner.Connect(new(35, 16), secondBattle, new(4, 14), locked: false, backLocked: true);
        corner.Spawn(
            Monster(476).At(21, 21),
            Monster(476).At(18, 40),
            Monster(177).At(15, 33),
            Monster(476).At(16, 18).Bonus());

        var (secondBattleEast, thirdBattleWest) = secondBattle.Connect(new(42, 14), thirdBattle, new(4, 14));
        secondBattle.Spawn(Monster(484).At(27, 16).Level(68), Monster(484).At(25, 12).Level(68).Bonus());
        secondBattle.OnKills(2, r => r.Spawn(Monster(476).At(17, 12).Bonus(), Monster(476).At(18, 19)))
            .OnKills(3, r => r.Spawn(Monster(476).At(23, 18)))
            .OnKills(4, r => r.Spawn(Monster(467).At(21, 14)));
        secondBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(secondBattleWest, secondBattleEast)
                .Say(Game18NConstString.QuickMissionComplete));

        // Cleared by its captain's fall, whatever else still stands.
        var (thirdBattleEast, _) = thirdBattle.Connect(new(42, 14), northCrossroads, new(4, 21), backLocked: false);
        thirdBattle.Spawn(
            Monster(484).At(27, 16),
            Monster(484).At(27, 11).Level(68),
            Monster(476).At(16, 17).Bonus(),
            Monster(467).At(21, 15));
        thirdBattle.OnKills(2, r => r.Spawn(Monster(484).At(23, 20)));
        thirdBattle.ClearedAfter(1, 467);
        thirdBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(thirdBattleWest, thirdBattleEast)
                .Say(Game18NConstString.QuickMissionComplete)
                .Dismiss());

        northCrossroads.Connect(new(25, 4), topHall, new(29, 35), locked: false);
        var (_, fourthBattleNorth) = northCrossroads.Connect(new(22, 41), fourthBattle, new(14, 4), locked: false, backLocked: true);

        topHall.Connect(new(4, 15), sideRoom, new(42, 14), locked: false);
        topHall.Spawn(
            Monster(476).At(27, 33).Bonus(),
            Monster(177).At(23, 26),
            Monster(177).At(18, 17),
            Monster(476).At(12, 15));
        topHall.OnKills(1, r => r.Spawn(Monster(476).At(23, 18)));

        var (sideRoomWest, secondHoldoutDoor) = sideRoom.Connect(new(4, 14), secondHoldout, new(42, 14));
        sideRoom.Spawn(
            Monster(177).At(26, 9),
            Monster(476).At(23, 18),
            Monster(476).At(15, 14).Bonus());
        sideRoom.OnKills(1, r => r.Spawn(Monster(177).At(32, 11)));
        sideRoom.OnEnter(r => r.OpenDoor(sideRoomWest));

        secondHoldout.OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(270)))
            .Every(TimeSpan.FromSeconds(30), r => r
                .Spawn(Monster(177).Anywhere().Count(2))
                .Say(Game18NConstString.EnemiesReinforcements), times: 9)
            .OnClockOut(r => r
                .OpenDoor(secondHoldoutDoor)
                .Say(Game18NConstString.QuickMissionComplete)
                .Dismiss()
                .Say(Game18NConstString.NewGoal));

        var (fourthBattleSouth, _) = fourthBattle.Connect(new(14, 42), eastBend, new(15, 4), backLocked: false);
        fourthBattle.Spawn(
            Monster(476).At(18, 36).Bonus(),
            Monster(476).At(14, 30),
            Monster(476).At(11, 25));
        fourthBattle.OnKills(2, r => r.Spawn(Monster(467).At(20, 24)))
            .OnKills(3, r => r.Spawn(Monster(467).At(16, 21)));
        fourthBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(fourthBattleNorth, fourthBattleSouth)
                .Say(Game18NConstString.QuickMissionComplete));

        eastBend.Connect(new(41, 25), eastHall, new(4, 15), locked: false);

        eastHall.Connect(new(29, 35), eastTurn, new(24, 4), locked: false);
        eastHall.Spawn(
            Monster(484).At(27, 20).Level(68).Bonus(),
            Monster(476).At(26, 30),
            Monster(476).At(11, 19));

        eastTurn.Connect(new(4, 29), descent, new(41, 19), locked: false);

        var (_, landingEast) = descent.Connect(new(4, 18), landing, new(42, 14), locked: false, backLocked: true);
        var (descentSouth, _) = descent.Connect(new(22, 38), secondLever, new(14, 4));
        descent.Spawn(
            Monster(177).At(32, 18).Bonus(),
            Monster(177).At(23, 27),
            Monster(476).At(19, 19));
        descent.OnEnter(r => r.OpenDoor(descentSouth));

        var (_, fifthBattleEast) = landing.Connect(new(4, 14), fifthBattle, new(42, 14), locked: false, backLocked: true);
        landing.Spawn(
            Monster(177).At(35, 16),
            Monster(467).At(27, 8),
            Monster(177).At(22, 13).Bonus());
        landing.OnKills(2, r => r.Spawn(Monster(177).At(11, 14), Monster(177).At(14, 19)));
        landing.OnEnter(r => r.OpenDoor(landingEast));

        fifthBattle.Spawn(Monster(484).At(30, 10), Monster(476).At(12, 10).Bonus());
        fifthBattle.OnKills(1, r => r.Spawn(Monster(177).At(19, 17), Monster(177).At(30, 17)))
            .OnKills(3, r => r.Spawn(Monster(467).At(23, 13)));
        fifthBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(fifthBattleWest, fifthBattleEast)
                .Say(Game18NConstString.QuickMissionComplete));

        // Its way back never opens.
        var (secondLeverSouth, _) = secondLever.Connect(new(14, 42), lowerTurn, new(24, 4), backLocked: false);
        secondLever.Spawn(
            Monster(469).At(14, 35).Bonus(),
            Monster(177).At(12, 24));
        secondLever.Lever(new(14, 37))
            .OnUse(r => r
                .OpenDoor(secondLeverSouth)
                .Say(Game18NConstString.NewGoal));

        lowerTurn.Connect(new(4, 29), lowerBend, new(41, 25), locked: false);

        lowerBend.Connect(new(15, 4), lowerHall, new(29, 35), locked: false);
        lowerBend.Spawn(
            Monster(177).At(31, 25).Bonus(),
            Monster(177).At(25, 16),
            Monster(177).At(20, 21));

        lowerHall.Connect(new(4, 15), lowerClimb, new(35, 16), locked: false);
        lowerHall.Spawn(
            Monster(177).At(25, 30),
            Monster(177).At(25, 20).Bonus(),
            Monster(177).At(17, 13));

        lowerClimb.Connect(new(15, 41), thirdLever, new(14, 4), locked: false, backLocked: true);

        // Its way back never opens.
        var (thirdLeverSouth, _) = thirdLever.Connect(new(14, 42), lastBend, new(15, 4), backLocked: false);
        thirdLever.Spawn(
            Monster(484).At(20, 25),
            Monster(177).At(17, 34).Bonus(),
            Monster(177).At(14, 18));
        thirdLever.OnKills(2, r => r.Spawn(Monster(469).At(13, 25)));
        thirdLever.Lever(new(15, 27))
            .OnUse(r => r
                .OpenDoor(thirdLeverSouth)
                .Say(Game18NConstString.NewGoal));

        lastBend.Connect(new(41, 25), lastBattle, new(4, 15), locked: false);

        var (lastBattleSouth, _) = lastBattle.Connect(new(29, 35), office, new(15, 20), backLocked: false);
        lastBattle.Spawn(
            Monster(177).At(27, 30),
            Monster(469).At(25, 20),
            Monster(177).At(10, 16).Bonus());
        lastBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(lastBattleSouth)
                .Say(Game18NConstString.QuickMissionComplete));

        office.Exit(new(15, 42), locked: false);
        office.OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(3)))
            .OnClockOut(r => r.Dialog(7119).Say(Game18NConstString.NewGoal))
            .OnDialogClosed(7119, r => r.Say(Game18NConstString.NewGoal));
    }
}

return new TimeSpace68();
