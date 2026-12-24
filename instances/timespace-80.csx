public class TimeSpace80 : TimeSpaceScript
{
    public TimeSpace80() : base(80, LanguageKey.TIMESPACE_80_TITLE)
    {
        Levels(81, 99);
        Start(14, 17);
        Requires(1012, 20);
        Lives(3);
        Special(5913, 1);

        var entrance = Room(5007, 5, 10);
        var sandRoom = Room(5007, 5, 9);
        var passage = Room(5007, 5, 8);
        var smogRoom = Room(5007, 5, 7);
        var spiritHall = Room(5007, 5, 6);
        var spiritRoom = Room(5007, 5, 5);
        var spiritCorridor = Room(5007, 5, 4);
        var silentHall = Room(5007, 5, 3);
        var northSpirits = Room(5007, 5, 2);
        var lastCorridor = Room(5007, 5, 1);
        var temple = Room(5009, 5, 0);
        var westHall = Room(5005, 4, 0);
        var travellerRoom = Room(5005, 3, 0);
        var exitRoom = Room(5005, 2, 0);

        entrance.Portal(new(17, 1), sandRoom, new(17, 33), locked: false);

        var sandRoomToPassage = sandRoom.Portal(new(17, 1), passage, new(17, 33));
        var sandRoomToEntrance = sandRoom.Portal(new(17, 33), entrance, new(17, 1));

        passage.Portal(new(17, 1), smogRoom, new(17, 33), locked: false);
        passage.Portal(new(17, 33), sandRoom, new(17, 1), locked: false);

        var smogRoomToSpiritHall = smogRoom.Portal(new(17, 1), spiritHall, new(17, 33));
        var smogRoomToPassage = smogRoom.Portal(new(17, 33), passage, new(17, 1));

        var spiritHallToSpiritRoom = spiritHall.Portal(new(17, 1), spiritRoom, new(17, 33));
        var spiritHallToSmogRoom = spiritHall.Portal(new(17, 33), smogRoom, new(17, 1));

        spiritRoom.Portal(new(17, 1), spiritCorridor, new(17, 33), locked: false);
        spiritRoom.Portal(new(17, 33), spiritHall, new(17, 1), locked: false);

        spiritCorridor.Portal(new(17, 1), silentHall, new(17, 33), locked: false);
        spiritCorridor.Portal(new(17, 33), spiritRoom, new(17, 1), locked: false);

        silentHall.Portal(new(17, 1), northSpirits, new(17, 33), locked: false);
        silentHall.Portal(new(17, 33), spiritCorridor, new(17, 1), locked: false);

        northSpirits.Portal(new(17, 1), lastCorridor, new(17, 33), locked: false);
        northSpirits.Portal(new(17, 33), silentHall, new(17, 1), locked: false);

        lastCorridor.Portal(new(17, 1), temple, new(17, 33), locked: false);
        lastCorridor.Portal(new(17, 33), northSpirits, new(17, 1), locked: false);

        var templeToLastCorridor = temple.Portal(new(17, 33), lastCorridor, new(17, 1));
        var templeToWestHall = temple.Portal(new(1, 18), westHall, new(33, 17));

        westHall.Portal(new(33, 17), temple, new(1, 18), locked: false);
        westHall.Portal(new(1, 18), travellerRoom, new(33, 17), locked: false);

        var travellerRoomToWestHall = travellerRoom.Portal(new(33, 17), westHall, new(1, 18));
        var travellerRoomToExitRoom = travellerRoom.Portal(new(1, 18), exitRoom, new(33, 17));

        var exitRoomToTravellerRoom = exitRoom.Portal(new(33, 17), travellerRoom, new(1, 18));
        var exitRoomExit = exitRoom.Exit(new(1, 18));

        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        sandRoom.Spawn(
            Monster(1204).At(26, 18),
            Monster(1204).At(17, 24),
            Monster(1204).At(9, 28),
            Monster(1204).At(25, 12),
            Monster(1204).At(16, 18))
            .OnCleared(r => r
            .Unlock(sandRoomToEntrance)
            .Unlock(sandRoomToPassage)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.QuickMissionComplete));
        sandRoom.OnKills(5, r => r.Spawn(
                Monster(1204).At(9, 13),
                Monster(1204).At(19, 15),
                Monster(1204).At(23, 25),
                Monster(1204).At(16, 30),
                Monster(1204).At(14, 22)));

        passage.Spawn(
            Monster(1204).At(7, 14),
            Monster(1204).At(24, 22),
            Monster(1204).At(21, 18),
            Monster(1204).At(6, 12),
            Monster(1204).At(20, 19));

        smogRoom.Spawn(
            Monster(1204).At(12, 6),
            Monster(1204).At(10, 24),
            Monster(1204).At(9, 12))
            .Spawn(Npc(2007).At(20, 20), Npc(2007).At(17, 15), Npc(2007).At(12, 17))
            .OnCleared(r => r
            .Unlock(smogRoomToSpiritHall)
            .Say(Game18NConstString.ADoorHasOpened)
            .Unlock(smogRoomToPassage)
            .Dialog(9472));
        smogRoom.OnKills(2, r => r.Spawn(Monster(1205).At(9, 12), Monster(1205).At(20, 6)))
            .OnKills(4, r => r.Spawn(Monster(1206).At(15, 22), Monster(1207).At(20, 24)));

        spiritHall.Spawn(Npc(2007).At(23, 20), Npc(2007).At(22, 15), Npc(2007).At(16, 22), Npc(2007).At(15, 13), Npc(2007).At(8, 14))
            .OnEnter(r => r.Dialog(9473))
            .OnDialogClosed(9473, r => r.Spawn(
                Monster(1207).At(20, 20),
                Monster(1204).At(13, 19),
                Monster(1204).At(16, 14),
                Monster(1204).At(16, 11)))
            .OnCleared(r => r
            .Unlock(spiritHallToSpiritRoom)
            .Unlock(spiritHallToSmogRoom)
            .Say(Game18NConstString.ADoorHasOpened)
            .Dialog(9474));

        spiritRoom.Spawn(
            Monster(1206).At(18, 27),
            Monster(1205).At(15, 28),
            Monster(1205).At(27, 14))
            .Spawn(Npc(2007).At(25, 23), Npc(2007).At(21, 16), Npc(2007).At(21, 11), Npc(2007).At(19, 25), Npc(2007).At(17, 13), Npc(2007).At(16, 21), Npc(2007).At(12, 20), Npc(2007).At(10, 10));

        spiritCorridor.Spawn(
            Monster(1207).At(16, 14),
            Monster(1207).At(22, 20))
            .Spawn(Npc(2007).At(24, 14), Npc(2007).At(23, 20), Npc(2007).At(21, 25), Npc(2007).At(20, 16), Npc(2007).At(17, 24), Npc(2007).At(17, 19), Npc(2007).At(17, 13), Npc(2007).At(17, 10), Npc(2007).At(14, 18), Npc(2007).At(14, 13), Npc(2007).At(12, 18));

        silentHall.Spawn(Npc(2007).At(25, 19), Npc(2007).At(25, 13), Npc(2007).At(23, 24), Npc(2007).At(21, 20), Npc(2007).At(21, 17), Npc(2007).At(20, 10), Npc(2007).At(18, 21), Npc(2007).At(17, 25), Npc(2007).At(17, 15), Npc(2007).At(15, 16), Npc(2007).At(14, 23), Npc(2007).At(14, 10), Npc(2007).At(13, 20), Npc(2007).At(13, 15), Npc(2007).At(9, 19), Npc(2007).At(9, 16))
            .OnEnter(r => r.Dialog(9475));

        northSpirits.Spawn(
            Monster(1207).At(21, 6),
            Monster(1204).At(13, 10),
            Monster(1207).At(8, 6))
            .Spawn(Npc(2007).At(20, 21), Npc(2007).At(19, 10), Npc(2007).At(16, 15), Npc(2007).At(14, 21));

        lastCorridor.Spawn(
            Monster(1204).At(26, 6),
            Monster(1204).At(20, 12),
            Monster(1204).At(12, 17))
            .Spawn(Npc(2007).At(22, 23), Npc(2007).At(21, 19), Npc(2007).At(19, 14), Npc(2007).At(17, 24), Npc(2007).At(16, 10), Npc(2007).At(15, 17), Npc(2007).At(12, 22));

        temple.Spawn(Npc(2007).At(21, 12), Npc(2007).At(20, 20), Npc(2007).At(15, 9), Npc(2007).At(14, 20))
            .OnEnter(r => r.Dialog(9477))
            .OnDialogClosed(9477, r => r.Spawn(
                Monster(1204).At(15, 15),
                Monster(1185).At(13, 8),
                Monster(1185).At(28, 23),
                Monster(1184).At(25, 23),
                Monster(1184).At(19, 23)))
            .OnCleared(r => r
            .Unlock(templeToLastCorridor)
            .Say(Game18NConstString.ADoorHasOpened)
            .Unlock(templeToWestHall)
            .Dialog(9478));
        temple.OnKills(4, r => r.Spawn(Monster(1184).At(25, 13), Monster(1184).At(28, 6), Monster(1184).At(24, 26)))
            .OnKills(6, r => r.Spawn(Monster(1185).At(25, 19), Monster(1185).At(27, 21)));

        westHall.Spawn(
            Monster(1207).At(15, 19),
            Monster(1205).At(18, 14),
            Monster(1206).At(15, 18),
            Monster(1204).At(9, 9))
            .Spawn(Npc(2007).At(22, 12), Npc(2007).At(18, 16), Npc(2007).At(17, 10), Npc(2007).At(13, 18), Npc(2007).At(9, 11));

        travellerRoom.ClearedAfter(1, 1908);
        travellerRoom.OnEnter(r => r.Dialog(9479))
            .OnDialogClosed(9479, r => r.Spawn(
                Monster(1185).At(27, 19),
                Monster(1185).At(21, 9),
                Monster(1184).At(24, 9),
                Monster(1184).At(6, 17),
                Monster(1184).At(27, 10),
                Monster(1908).At(15, 14).FallsAt(70)))
            .OnCleared(r => r
            .Dismiss()
            .Unlock(travellerRoomToWestHall)
            .Unlock(travellerRoomToExitRoom)
            .Say(Game18NConstString.ADoorHasOpened)
            .Dialog(9480));
        travellerRoom.OnKills(2, r => r.Spawn(
                Monster(1184).At(10, 11),
                Monster(1184).At(11, 12),
                Monster(1185).At(7, 14),
                Monster(1185).At(23, 27),
                Monster(1185).At(17, 24)));

        exitRoom.OnEnter(r => r.Dialog(9481))
            .OnDialogClosed(9481, r => r.Spawn(
                Monster(1184).At(19, 12),
                Monster(1185).At(12, 13),
                Monster(1185).At(19, 12),
                Monster(1185).At(10, 10),
                Monster(1184).At(20, 22),
                Monster(1184).At(21, 18),
                Monster(1184).At(13, 7)))
            .OnCleared(r => r
            .Unlock(exitRoomToTravellerRoom)
            .Say(Game18NConstString.ADoorHasOpened)
            .Unlock(exitRoomExit)
            .Dialog(9482));
        exitRoom.OnKills(6, r => r.Spawn(
                Monster(1184).At(22, 16),
                Monster(1184).At(27, 9),
                Monster(1184).At(12, 11),
                Monster(1185).At(13, 25)))
            .OnKills(9, r => r.Spawn(
                Monster(1184).At(27, 21),
                Monster(1184).At(16, 22),
                Monster(1185).At(13, 24),
                Monster(1185).At(25, 6)));
    }
}

return new TimeSpace80();
