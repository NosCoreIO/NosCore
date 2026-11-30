public class TimeSpace70 : TimeSpaceScript
{
    public TimeSpace70() : base(70, "Un ver bizarre")
    {
        Levels(72, 99);
        Start(19, 13);
        Requires(1012, 7);
        Lives(2);
        Clock(TimeSpan.FromSeconds(1800));
        Draw(1012, 5);
        Draw(1013, 3);
        Draw(2224, 2);
        GoldPerKill(244.8m);
        Reputation(1080);

        var entrance = Room(4630, 4, 5);
        var crossroads = Room(4640, 5, 5);
        var northHall = Room(4631, 5, 4);
        var northBend = Room(4634, 5, 3);
        var northTurn = Room(4635, 6, 3);
        var firstPassage = Room(4631, 6, 4);
        var secondPassage = Room(4631, 6, 5);
        var emptyPassage = Room(4631, 6, 6);
        var firstBattle = Room(4633, 6, 7);
        var southHall = Room(4631, 5, 6);
        var southPassage = Room(4631, 5, 7);
        var southBend = Room(4633, 5, 8);
        var southGallery = Room(4630, 6, 8);
        var secondBattle = Room(4630, 7, 8);
        var eastTurn = Room(4636, 8, 8);
        var den = Room(4674, 8, 7);
        var eastPassage = Room(4631, 8, 6);
        var eastHall = Room(4635, 8, 5);
        var junction = Room(4638, 7, 5);
        var upperPassage = Room(4631, 7, 4);
        var lowerPassage = Room(4631, 7, 6);
        var sideTurn = Room(4636, 7, 7);
        var lastHall = Room(4631, 7, 3);
        var lastBattle = Room(4631, 7, 2);

        entrance.Portal(new(42, 14), crossroads, new(4, 21), locked: false);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        crossroads.Portal(new(25, 4), northHall, new(14, 42), locked: false);
        crossroads.Portal(new(22, 41), southHall, new(14, 4), locked: false);
        crossroads.Portal(new(4, 21), entrance, new(42, 14), locked: false);

        northHall.Portal(new(14, 4), northBend, new(15, 41), locked: false);
        northHall.Portal(new(14, 42), crossroads, new(25, 4), locked: false);
        northHall.Spawn(
                Monster(476).At(16, 23),
                Monster(476).At(12, 17),
                Monster(484).At(11, 29).Bonus())
            .OnKills(2, r => r.Spawn(Monster(484).At(18, 11)));

        northBend.Portal(new(35, 16), northTurn, new(4, 15), locked: false);
        northBend.Portal(new(15, 41), northHall, new(14, 4), locked: false);
        northBend.Spawn(Monster(476).At(18, 26).Bonus());

        northTurn.Portal(new(29, 35), firstPassage, new(14, 4), locked: false);
        northTurn.Portal(new(4, 15), northBend, new(35, 16), locked: false);

        firstPassage.Portal(new(14, 4), northTurn, new(29, 35), locked: false);
        firstPassage.Portal(new(14, 42), secondPassage, new(14, 4), locked: false);
        firstPassage.Spawn(
                Monster(484).At(12, 16),
                Monster(484).At(11, 33).Bonus(),
                Monster(476).At(12, 8))
            .OnKills(2, r => r.Spawn(Monster(484).At(19, 23)));

        secondPassage.Portal(new(14, 4), firstPassage, new(14, 42), locked: false);
        secondPassage.Portal(new(14, 42), emptyPassage, new(14, 4), locked: false);
        secondPassage.Spawn(
                Monster(484).At(20, 39),
                Monster(476).At(11, 33),
                Monster(484).At(9, 19).Bonus())
            .OnKills(1, r => r.Spawn(Monster(484).At(17, 23)))
            .OnKills(2, r => r.Spawn(Monster(484).At(17, 31)));

        emptyPassage.Portal(new(14, 4), secondPassage, new(14, 42), locked: false);
        emptyPassage.Portal(new(14, 42), firstBattle, new(15, 4), locked: false);

        // A dead end: its door to the side turn never opens.
        var firstBattleNorth = firstBattle.Portal(new(15, 4), emptyPassage, new(14, 42));
        firstBattle.Portal(new(41, 25), sideTurn, new(4, 29));
        firstBattle.Spawn(
                Monster(484).At(28, 27).Bonus(),
                Monster(476).At(18, 25))
            .OnKills(1, r => r.Spawn(Monster(484).At(24, 21)))
            .OnKills(2, r => r.Spawn(Monster(484).At(31, 21)))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(firstBattleNorth)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        southHall.Portal(new(14, 4), crossroads, new(22, 41), locked: false);
        southHall.Portal(new(14, 42), southPassage, new(14, 4), locked: false);
        southHall.Spawn(
                Monster(476).At(18, 15).Bonus(),
                Monster(476).At(15, 26),
                Monster(476).At(11, 17))
            .OnKills(2, r => r.Spawn(Monster(476).At(11, 36), Monster(476).At(18, 30)));

        southPassage.Portal(new(14, 4), southHall, new(14, 42), locked: false);
        southPassage.Portal(new(14, 42), southBend, new(15, 4), locked: false);
        southPassage.Spawn(
                Monster(476).At(19, 37),
                Monster(476).At(14, 25).Bonus(),
                Monster(476).At(9, 38))
            .OnKills(2, r => r.Spawn(Monster(476).At(11, 17), Monster(476).At(20, 13)));

        southBend.Portal(new(15, 4), southPassage, new(14, 42), locked: false);
        southBend.Portal(new(41, 25), southGallery, new(4, 14), locked: false);

        southGallery.Portal(new(42, 14), secondBattle, new(4, 14), locked: false);
        southGallery.Portal(new(4, 14), southBend, new(41, 25), locked: false);
        southGallery.Spawn(
                Monster(484).At(37, 18),
                Monster(484).At(15, 13),
                Monster(484).At(11, 19).Bonus())
            .OnKills(2, r => r.Spawn(Monster(484).At(27, 19), Monster(484).At(34, 9)));

        // Ends as the giant larva falls, the larvae still standing crawling off.
        var secondBattleEast = secondBattle.Portal(new(42, 14), eastTurn, new(4, 29));
        var secondBattleWest = secondBattle.Portal(new(4, 14), southGallery, new(42, 14));
        secondBattle.Spawn(Monster(484).At(17, 17).Bonus())
            .ClearedAfter(1, 470)
            .OnKills(1, r => r.Spawn(Monster(484).At(20, 9)))
            .OnKills(2, r => r.Spawn(Monster(476).At(26, 16)))
            .OnKills(3, r => r.Spawn(Monster(470).At(23, 13), Monster(484).At(23, 20)))
            .OnKills(4, r => r.Spawn(Monster(484).At(31, 11)))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Dismiss()
                .Unlock(secondBattleEast, secondBattleWest)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        // Its way back never opens.
        eastTurn.Portal(new(24, 4), den, new(15, 42), locked: false);
        eastTurn.Portal(new(4, 29), secondBattle, new(42, 14));
        eastTurn.OnEnter(r => r.Dialog(7126));

        var denNorth = den.Portal(new(15, 20), eastPassage, new(14, 42));
        var denSouth = den.Portal(new(15, 42), eastTurn, new(24, 4));
        den.OnEnter(r => r.Dialog(7124))
            .OnDialogClosed(7124, r => r
                .Spawn(
                    Monster(484).At(11, 36),
                    Monster(476).At(9, 27).Bonus())
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_OPPONENTS))
            .OnKills(1, r => r.Spawn(Monster(484).At(18, 25)))
            .OnCleared(r => r
                .Unlock(denNorth, denSouth)
                .Say(Game18NConstString.ADoorHasOpened)
                .Dialog(7125));

        // Its way back to the den never opens.
        eastPassage.Portal(new(14, 4), eastHall, new(29, 35), locked: false);
        eastPassage.Portal(new(14, 42), den, new(15, 20));

        eastHall.Portal(new(29, 35), eastPassage, new(14, 4), locked: false);
        eastHall.Portal(new(4, 15), junction, new(38, 24), locked: false);
        eastHall.Spawn(
                Monster(484).At(27, 29),
                Monster(476).At(26, 19).Bonus(),
                Monster(484).At(13, 14))
            .OnKills(1, r => r.Spawn(Monster(476).At(16, 20)));

        var junctionNorth = junction.Portal(new(19, 4), upperPassage, new(14, 42));
        junction.Portal(new(38, 24), eastHall, new(4, 15), locked: false);
        junction.Portal(new(19, 41), lowerPassage, new(14, 4), locked: false);
        junction.Spawn(
            Monster(484).At(23, 23),
            Monster(484).At(25, 10),
            Monster(484).At(16, 18),
            Monster(484).At(14, 32).Bonus());
        junction.OnEnter(r => r.Unlock(junctionNorth).Say(Game18NConstString.ADoorHasOpened));

        upperPassage.Portal(new(14, 4), lastHall, new(14, 42), locked: false);
        upperPassage.Portal(new(14, 42), junction, new(19, 4), locked: false);

        lowerPassage.Portal(new(14, 4), junction, new(19, 41), locked: false);
        lowerPassage.Portal(new(14, 42), sideTurn, new(24, 4), locked: false);
        lowerPassage.Spawn(
                Monster(467).At(19, 18).Bonus(),
                Monster(484).At(15, 31),
                Monster(467).At(12, 25))
            .OnKills(2, r => r.Spawn(Monster(484).At(11, 13)));

        // Its door to the first battle never opens.
        sideTurn.Portal(new(24, 4), lowerPassage, new(14, 42), locked: false);
        sideTurn.Portal(new(4, 29), firstBattle, new(41, 25));
        sideTurn.Spawn(
            Monster(476).At(23, 18).Bonus(),
            Monster(476).At(18, 30),
            Monster(467).At(21, 6),
            Monster(476).At(11, 26));

        lastHall.Portal(new(14, 4), lastBattle, new(14, 42), locked: false);
        lastHall.Portal(new(14, 42), upperPassage, new(14, 4), locked: false);
        lastHall.Spawn(
            Monster(484).At(16, 26),
            Monster(484).At(17, 15),
            Monster(484).At(12, 25),
            Monster(484).At(10, 34).Bonus());

        // Its way back never opens; the exit opens as it is cleared, and the run is won once the talk the
        // exit opens is closed.
        lastBattle.Portal(new(14, 42), lastHall, new(14, 4));
        var exit = lastBattle.Exit(new(14, 4));
        exit.OnReached(r => r.Say(Game18NConstString.PleaseWait))
            .WinsAfterDialog(7127);
        lastBattle.Spawn(
                Monster(476).At(21, 16),
                Monster(476).At(19, 22).Bonus())
            .OnKills(2, r => r.Spawn(Monster(467).At(17, 19)))
            .OnKills(3, r => r.Spawn(Monster(484).At(11, 25), Monster(484).At(16, 10)))
            .OnKills(5, r => r.Spawn(Monster(484).At(8, 18), Monster(469).At(14, 17)))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(exit)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));
    }
}

return new TimeSpace70();
