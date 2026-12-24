public class TimeSpace37 : TimeSpaceScript
{
    public TimeSpace37() : base(37, LanguageKey.TIMESPACE_37_TITLE)
    {
        Levels(47, 99);
        Start(9, 10);
        Requires(1012, 4);
        Lives(2);
        Clock(TimeSpan.FromSeconds(240));
        Draw(157, 1);
        Draw(159, 1);
        Draw(161, 1);
        Special(1021, 2);
        Reward(2127, 1);
        Reward(1087, 1);
        Reputation(470);

        var entrance = Room(4202, 0, 9);
        var briefing = Room(4205, 1, 9);
        var crossroads = Room(4200, 2, 9);
        var northWoods = Room(4208, 2, 8);
        var northPath = Room(4205, 3, 8);
        var leverRoom = Room(4205, 4, 8);
        var northGate = Room(4205, 5, 8);
        var kenkoDen = Room(4204, 6, 8);
        var middlePath = Room(4213, 3, 9);
        var middleGate = Room(4213, 4, 9);
        var westCell = Room(4201, 2, 10);
        var eastCell = Room(4201, 3, 10);
        var southDen = Room(4201, 4, 10);
        var kenkoHall = Room(4213, 5, 9);
        var trapRoom = Room(4201, 5, 10);
        var eastCorner = Room(4209, 6, 9);
        var eastPath = Room(4206, 6, 10);
        var lastDen = Room(4210, 6, 11);
        var firstReturn = Room(4205, 5, 11);
        var secondReturn = Room(4205, 4, 11);
        var thirdReturn = Room(4205, 3, 11);
        var exitRoom = Room(4205, 2, 11);

        entrance.Portal(new(28, 15), briefing, new(1, 15), locked: false);

        briefing.Portal(new(28, 15), crossroads, new(1, 15), locked: false);
        briefing.Portal(new(1, 15), entrance, new(28, 15), locked: false);

        crossroads.Portal(new(14, 1), northWoods, new(14, 28), locked: false);
        crossroads.Portal(new(28, 15), middlePath, new(1, 15), locked: false);
        crossroads.Portal(new(14, 28), westCell, new(14, 1), locked: false);
        crossroads.Portal(new(1, 15), briefing, new(28, 15), locked: false);

        northWoods.Portal(new(28, 15), northPath, new(1, 15), locked: false);
        northWoods.Portal(new(14, 28), crossroads, new(14, 1), locked: false);

        northPath.Portal(new(28, 15), leverRoom, new(1, 15), locked: false);
        northPath.Portal(new(1, 15), northWoods, new(28, 15), locked: false);

        var leverRoomToNorthGate = leverRoom.Portal(new(28, 15), northGate, new(1, 15));
        leverRoom.Portal(new(1, 15), northPath, new(28, 15), locked: false);
        var leverRoomLever = leverRoom.Lever(new(14, 14));

        northGate.Portal(new(28, 15), kenkoDen, new(1, 15), locked: false);
        northGate.Portal(new(1, 15), leverRoom, new(28, 15), locked: false);

        var kenkoDenToNorthGate = kenkoDen.Portal(new(1, 15), northGate, new(28, 15));
        // Pulling it opens nothing the run shows.
        kenkoDen.Lever(new(14, 22));

        middlePath.Portal(new(28, 15), middleGate, new(1, 15), locked: false);
        middlePath.Portal(new(14, 28), eastCell, new(14, 1), locked: false);
        middlePath.Portal(new(1, 15), crossroads, new(28, 15), locked: false);

        var middleGateToKenkoHall = middleGate.Portal(new(28, 15), kenkoHall, new(1, 15));
        middleGate.Portal(new(14, 28), southDen, new(14, 1), locked: false);
        middleGate.Portal(new(1, 15), middlePath, new(28, 15), locked: false);

        var westCellToCrossroads = westCell.Portal(new(14, 1), crossroads, new(14, 28));
        var westCellLever = westCell.Lever(new(12, 14));

        var eastCellToMiddlePath = eastCell.Portal(new(14, 1), middlePath, new(14, 28));
        var eastCellLever = eastCell.Lever(new(12, 15));

        var southDenToMiddleGate = southDen.Portal(new(14, 1), middleGate, new(14, 28));

        var kenkoHallToEastCorner = kenkoHall.Portal(new(28, 15), eastCorner, new(1, 15));
        var kenkoHallToTrapRoom = kenkoHall.Portal(new(14, 28), trapRoom, new(14, 1));
        var kenkoHallToMiddleGate = kenkoHall.Portal(new(1, 15), middleGate, new(28, 15));

        var trapRoomToKenkoHall = trapRoom.Portal(new(14, 1), kenkoHall, new(14, 28));

        eastCorner.Portal(new(14, 28), eastPath, new(14, 1), locked: false);
        eastCorner.Portal(new(1, 15), kenkoHall, new(28, 15), locked: false);

        eastPath.Portal(new(14, 1), eastCorner, new(14, 28), locked: false);
        eastPath.Portal(new(14, 28), lastDen, new(15, 1), locked: false);

        var lastDenToEastPath = lastDen.Portal(new(15, 1), eastPath, new(14, 28));
        var lastDenToFirstReturn = lastDen.Portal(new(1, 15), firstReturn, new(28, 15));

        firstReturn.Portal(new(28, 15), lastDen, new(1, 15), locked: false);
        firstReturn.Portal(new(1, 15), secondReturn, new(28, 15), locked: false);

        secondReturn.Portal(new(28, 15), firstReturn, new(1, 15), locked: false);
        secondReturn.Portal(new(1, 15), thirdReturn, new(28, 15), locked: false);

        thirdReturn.Portal(new(28, 15), secondReturn, new(1, 15), locked: false);
        thirdReturn.Portal(new(1, 15), exitRoom, new(28, 15), locked: false);

        var exitRoomToThirdReturn = exitRoom.Portal(new(28, 15), thirdReturn, new(1, 15));
        var exitRoomExit = exitRoom.Exit(new(1, 15));

        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        briefing.OnEnter(r => r.Dialog(6156));

        crossroads.Spawn(
            Monster(85).At(17, 18).Bonus(),
            Monster(85).At(18, 9),
            Monster(85).At(13, 17));
        crossroads.OnKills(1, r => r.Spawn(Monster(85).At(9, 11)))
            .OnKills(3, r => r.Spawn(Monster(62).At(15, 20)))
            .OnKills(4, r => r.Spawn(Monster(62).At(8, 16), Monster(62).At(19, 14)))
            .OnKills(6, r => r.Spawn(Monster(75).At(13, 12)));

        northWoods.Spawn(
            Monster(138).At(25, 18),
            Monster(138).At(18, 13).Bonus(),
            Monster(138).At(7, 20));
        northWoods.OnKills(3, r => r.Spawn(Monster(73).At(9, 9), Monster(73).At(18, 9)))
            .OnKills(4, r => r.Spawn(Monster(61).At(13, 14)))
            .OnKills(5, r => r.Spawn(Monster(61).At(8, 16)))
            .OnKills(6, r => r.Spawn(Monster(69).At(16, 19)))
            .OnKills(8, r => r.Spawn(Monster(69).At(13, 11), Monster(69).At(20, 14)));

        northPath.Spawn(
            Monster(85).At(22, 19),
            Monster(85).At(17, 10).Bonus(),
            Monster(85).At(17, 14));
        northPath.OnKills(1, r => r.Spawn(Monster(85).At(9, 11)))
            .OnKills(3, r => r.Spawn(Monster(62).At(15, 20)))
            .OnKills(4, r => r.Spawn(Monster(62).At(8, 16), Monster(62).At(19, 14)))
            .OnKills(6, r => r.Spawn(Monster(75).At(13, 12)));
        leverRoomLever.OnUse(r => r
            .Unlock(leverRoomToNorthGate)
            .Say(Game18NConstString.ADoorHasOpened));

        northGate.Spawn(
            Monster(85).At(17, 15),
            Monster(85).At(20, 7),
            Monster(85).At(15, 21).Bonus(),
            Monster(62).At(8, 16),
            Monster(62).At(19, 14));
        northGate.OnKills(1, r => r.Spawn(Monster(85).At(9, 11)))
            .OnKills(3, r => r.Spawn(Monster(62).At(15, 20)))
            .OnKills(6, r => r.Spawn(Monster(75).At(13, 12)));

        kenkoDen.Spawn(Monster(152).At(20, 14), Monster(152).At(18, 9).Bonus())
            .OnEnter(r => r.Dialog(6157))
            .OnCleared(r => r
            .Unlock(kenkoDenToNorthGate)
            .AddTime(TimeSpan.FromSeconds(180))
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.QuickMissionComplete));
        kenkoDen.OnKills(2, r => r.Spawn(Monster(152).At(18, 18)))
            .OnKills(3, r => r.Spawn(Monster(147).At(11, 8)))
            .OnKills(4, r => r.Spawn(Monster(147).At(12, 13), Monster(147).At(16, 20)))
            .OnKills(5, r => r.Spawn(Monster(147).At(9, 17)));

        middlePath.Spawn(
            Monster(138).At(18, 18),
            Monster(138).At(17, 16),
            Monster(138).At(12, 25).Bonus());
        middlePath.OnKills(3, r => r.Spawn(Monster(73).At(9, 9), Monster(73).At(18, 9)))
            .OnKills(4, r => r.Spawn(Monster(61).At(13, 14)))
            .OnKills(5, r => r.Spawn(Monster(61).At(8, 16)))
            .OnKills(6, r => r.Spawn(Monster(69).At(16, 19)))
            .OnKills(8, r => r.Spawn(Monster(69).At(13, 11), Monster(69).At(20, 14)));

        westCell.Spawn(
            Monster(84).At(23, 18).Bonus(),
            Monster(84).At(17, 18),
            Monster(84).At(11, 18),
            Monster(84).At(6, 16))
            .OnEnter(r => r.Say(LanguageKey.TIMESPACE_WRONGLY_LOCKED_UP));
        westCell.OnKills(2, r => r.Spawn(Monster(69).At(22, 11)))
            .OnKills(3, r => r.Spawn(Monster(69).At(15, 9)))
            .OnKills(4, r => r.Spawn(Monster(69).At(8, 12)));
        westCellLever.OnUse(r => r
            .Unlock(westCellToCrossroads)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(LanguageKey.TIMESPACE_WRONGLY_LOCKED_UP));

        eastCell.Spawn(
            Monster(138).At(22, 13),
            Monster(138).At(18, 11),
            Monster(138).At(13, 11),
            Monster(138).At(8, 12).Bonus())
            .OnEnter(r => r.Say(LanguageKey.TIMESPACE_WRONGLY_LOCKED_UP));
        eastCell.OnKills(1, r => r.Spawn(Monster(138).At(12, 19), Monster(138).At(18, 19)))
            .OnKills(4, r => r.Spawn(Monster(62).At(8, 16)))
            .OnKills(6, r => r.Spawn(Monster(62).At(14, 18), Monster(62).At(21, 15)));
        eastCellLever.OnUse(r => r
            .Unlock(eastCellToMiddlePath)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(LanguageKey.TIMESPACE_WRONGLY_LOCKED_UP));

        southDen.Spawn(
            Monster(149).At(22, 12),
            Monster(149).At(17, 12).Bonus(),
            Monster(149).At(12, 12),
            Monster(152).At(12, 16))
            .OnEnter(r => r.Dialog(6157))
            .OnCleared(r => r
            .Unlock(southDenToMiddleGate)
            .AddTime(TimeSpan.FromSeconds(150))
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.QuickMissionComplete)
            .Unlock(middleGateToKenkoHall));
        southDen.OnKills(3, r => r.Spawn(Monster(152).At(16, 16)))
            .OnKills(5, r => r.Spawn(Monster(147).At(19, 20)))
            .OnKills(6, r => r.Spawn(Monster(147).At(10, 18), Monster(147).At(18, 8)));

        kenkoHall.Spawn(
            Monster(149).At(22, 12).Bonus(),
            Monster(149).At(17, 12),
            Monster(149).At(12, 12),
            Monster(147).At(18, 8))
            .OnEnter(r => r.Dialog(6157))
            .OnCleared(r => r
            .Unlock(kenkoHallToMiddleGate)
            .Unlock(kenkoHallToEastCorner)
            .Say(Game18NConstString.ADoorHasOpened)
            .Unlock(kenkoHallToTrapRoom));
        kenkoHall.OnKills(2, r => r.Spawn(Monster(152).At(12, 16)))
            .OnKills(3, r => r.Spawn(Monster(152).At(16, 16)))
            .OnKills(5, r => r.Spawn(Monster(147).At(19, 20)))
            .OnKills(6, r => r.Spawn(Monster(147).At(10, 18)));

        trapRoom.OnEnter(r => r
            .StartRoomClock(TimeSpan.FromSeconds(40))
            .After(TimeSpan.FromSeconds(40), r => r
                .Unlock(trapRoomToKenkoHall)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(LanguageKey.TIMESPACE_TRAPPED)
                .Say(LanguageKey.TIMESPACE_EXIT_IS_OPEN)
                .StopRoomClock()));

        eastPath.Spawn(
            Monster(85).At(25, 16),
            Monster(85).At(18, 5),
            Monster(85).At(20, 17).Bonus());
        eastPath.OnKills(1, r => r.Spawn(Monster(85).At(9, 11)))
            .OnKills(3, r => r.Spawn(Monster(62).At(15, 20)))
            .OnKills(4, r => r.Spawn(Monster(62).At(8, 16), Monster(62).At(19, 14)))
            .OnKills(6, r => r.Spawn(Monster(75).At(13, 12)));

        lastDen.Spawn(
            Monster(149).At(22, 12).Bonus(),
            Monster(149).At(17, 12),
            Monster(149).At(12, 12))
            .OnEnter(r => r.Dialog(6158))
            .OnCleared(r => r
            .Unlock(lastDenToEastPath)
            .Unlock(lastDenToFirstReturn)
            .Say(Game18NConstString.ADoorHasOpened));
        lastDen.OnKills(2, r => r.Spawn(Monster(152).At(12, 16)))
            .OnKills(3, r => r.Spawn(Monster(152).At(16, 16)))
            .OnKills(5, r => r.Spawn(Monster(147).At(19, 20)))
            .OnKills(6, r => r.Spawn(Monster(147).At(10, 18), Monster(147).At(18, 8)));

        secondReturn.Spawn(
            Monster(138).At(23, 20),
            Monster(138).At(25, 15),
            Monster(138).At(10, 10).Bonus());
        secondReturn.OnKills(3, r => r.Spawn(Monster(73).At(9, 9), Monster(73).At(18, 9)))
            .OnKills(4, r => r.Spawn(Monster(61).At(13, 14)))
            .OnKills(5, r => r.Spawn(Monster(61).At(8, 16)))
            .OnKills(6, r => r.Spawn(Monster(69).At(16, 19)))
            .OnKills(8, r => r.Spawn(Monster(69).At(13, 11), Monster(69).At(20, 14)));

        thirdReturn.Spawn(
            Monster(85).At(18, 5),
            Monster(85).At(18, 9).Bonus(),
            Monster(85).At(15, 22));
        thirdReturn.OnKills(1, r => r.Spawn(Monster(85).At(9, 11)))
            .OnKills(3, r => r.Spawn(Monster(62).At(15, 20)))
            .OnKills(4, r => r.Spawn(Monster(62).At(8, 16), Monster(62).At(19, 14)))
            .OnKills(6, r => r.Spawn(Monster(75).At(13, 12)));

        exitRoom.Spawn(
            Monster(149).At(22, 12),
            Monster(149).At(17, 12).Bonus(),
            Monster(149).At(12, 12))
            .Spawn(Npc(319).At(20, 16))
            .OnEnter(r => r.Dialog(6159))
            .OnCleared(r => r
            .Unlock(exitRoomExit)
            .Unlock(exitRoomToThirdReturn)
            .Dialog(6160)
            .Say(Game18NConstString.ADoorHasOpened));
        exitRoom.OnKills(2, r => r.Spawn(Monster(152).At(12, 16)))
            .OnKills(3, r => r.Spawn(Monster(152).At(16, 16)))
            .OnKills(5, r => r.Spawn(Monster(147).At(19, 20)))
            .OnKills(6, r => r.Spawn(Monster(147).At(10, 18), Monster(147).At(18, 8)));
    }
}

return new TimeSpace37();
