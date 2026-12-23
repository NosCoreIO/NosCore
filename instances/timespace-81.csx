using System.Linq;

public class TimeSpace81 : TimeSpaceScript
{
    public TimeSpace81() : base(81, LanguageKey.TIMESPACE_81_TITLE)
    {
        Levels(81, 99);
        Start(16, 13);
        Requires(1012, 20);
        Lives(3);

        var entrance = Room(214, 5, 11);
        var firstFight = Room(217, 5, 10);
        var protectorsHall = Room(214, 5, 9);
        var turnedProtectors = Room(217, 5, 8);
        var hounds = Room(217, 5, 7);
        var brokenLever = Room(218, 5, 6);
        var westPath = Room(215, 4, 6);
        var spiderPath = Room(215, 3, 6);
        var westCrossing = Room(217, 2, 6);
        var southPath = Room(214, 2, 7);
        var siege = Room(217, 2, 8);
        var northPath = Room(214, 2, 5);
        var trapLever = Room(217, 2, 4);
        var ambush = Room(214, 5, 5);
        var houndPath = Room(214, 5, 4);
        var eastCrossing = Room(217, 5, 3);
        var eastPath = Room(215, 6, 3);
        var secondAmbush = Room(214, 5, 2);
        var lastLever = Room(217, 5, 1);
        var sealRoom = Room(217, 7, 3);
        var brokenSeal = Room(217, 8, 3);

        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));
        var (_, firstFightBack) = entrance.Connect(new(16, 1), firstFight, new(8, 30), locked: false, backLocked: true);

        var (firstFightOut, _) = firstFight.Connect(new(23, 2), protectorsHall, new(16, 38), backLocked: false);
        firstFight.Spawn(
                Monster(1042).At(22, 16).Bonus(),
                Monster(1043).At(22, 5),
                Monster(1045).At(20, 6),
                Monster(1045).At(26, 7),
                Monster(1045).At(25, 15).OnDeath(r => r.Spawn(Monster(1043).At(11, 20))))
            .Spawn(Protectors((23, 16), (9, 18), (23, 23), (17, 17), (27, 7)))
            .OnCleared(r => r.OpenDoor(firstFightBack, firstFightOut).Say(Game18NConstString.QuickMissionComplete));

        var (_, turnedBack) = protectorsHall.Connect(new(16, 1), turnedProtectors, new(8, 30), locked: false, backLocked: true);
        protectorsHall.Spawn(Protectors((14, 17), (17, 8), (17, 18), (19, 15), (20, 6), (16, 34)));

        var (turnedOut, houndsBack) = turnedProtectors.Connect(new(23, 2), hounds, new(8, 30));
        turnedProtectors.OnEnter(r => r.Dialog(9486))
            .OnDialogClosed(9486, r => r.Spawn(
                Monster(1045).At(27, 11).Bonus(),
                Monster(2010).At(5, 9),
                Monster(2010).At(26, 17).OnDeath(r => r.Spawn(Monster(2010).At(14, 24))),
                Monster(2010).At(17, 14).OnDeath(r => r.Spawn(
                    Monster(2010).At(14, 18).OnDeath(r => r.Spawn(Monster(2010).At(13, 19)))))))
            .OnCleared(r => r.OpenDoor(turnedBack, turnedOut).Dialog(9487));

        var (houndsOut, brokenLeverBack) = hounds.Connect(new(23, 2), brokenLever, new(11, 30));
        hounds.Spawn(
                Monster(1045).At(19, 19).Bonus().OnDeath(r => r.Spawn(Monster(1043).At(16, 5))),
                Monster(1045).At(17, 11)
                    .OnFirstKill(r => r.Spawn(Monster(1042).At(22, 7)))
                    .OnDeath(r => r.Spawn(Monster(1043).At(21, 8))),
                Monster(1045).At(13, 11),
                Monster(1045).At(7, 7),
                Monster(1045).At(19, 6))
            .Spawn(Protectors((20, 20), (19, 13), (27, 19), (5, 27), (14, 20)))
            .OnCleared(r => r.OpenDoor(houndsBack, houndsOut).Say(Game18NConstString.QuickMissionComplete));

        // The traveller breaks the lever in his talk: pulling it opens nothing, and the way on is the trap lever's.
        brokenLever.Lever(new(6, 7));
        var (brokenLeverWest, _) = brokenLever.Connect(new(1, 11), westPath, new(38, 16), backLocked: false);
        var (brokenLeverNorth, ambushBack) = brokenLever.Connect(new(20, 1), ambush, new(16, 38));
        brokenLever.Spawn(Protectors((21, 22), (14, 27), (20, 17), (10, 24), (20, 15)))
            .OnEnter(r => r.Dialog(9490))
            .OnDialogClosed(9490, r => r.Spawn(
                Monster(1045).At(6, 13),
                Monster(2010).At(22, 9).Bonus(),
                Monster(2010).At(17, 8),
                Monster(2010).At(10, 17),
                Monster(2010).At(8, 10),
                Monster(2010).At(19, 12),
                Monster(2010).At(8, 20),
                Monster(2010).At(25, 7).OnDeath(r => r.Spawn(
                    Pack(2010, (12, 8), (26, 7), (15, 12), (9, 14), (6, 23), (25, 20), (16, 6))))))
            .OnCleared(r => r.OpenDoor(brokenLeverBack, brokenLeverWest).Dialog(9491));

        westPath.Connect(new(2, 16), spiderPath, new(38, 16), locked: false);
        westPath.Spawn(Monster(1043).At(12, 20).Bonus(), Monster(1042).At(35, 20));

        spiderPath.Connect(new(2, 16), westCrossing, new(29, 24), locked: false);
        spiderPath.Spawn(Monster(1043).At(18, 16).Bonus(), Monster(1043).At(26, 17));

        westCrossing.Connect(new(8, 30), southPath, new(16, 1), locked: false);
        westCrossing.Connect(new(23, 2), northPath, new(16, 38), locked: false);
        westCrossing.Spawn(
            Monster(1042).At(27, 6).Bonus(),
            Monster(1042).At(24, 8),
            Monster(1042).At(13, 17),
            Monster(1042).At(26, 12));

        var (_, siegeBack) = southPath.Connect(new(16, 38), siege, new(23, 2), locked: false, backLocked: true);
        southPath.Spawn(Monster(1045).At(19, 34).Bonus(), Monster(1045).At(16, 15));

        siege.OnEnter(r => r
                .StartRoomClock(TimeSpan.FromSeconds(200))
                .Spawn(Monster(1043).At(19, 22), Monster(1045).At(5, 27))
                .Say(Game18NConstString.EnemiesReinforcements)
                .After(TimeSpan.FromSeconds(30), r => Reinforce(r, Monster(1043).At(19, 24), Monster(1045).At(8, 12)))
                .After(TimeSpan.FromSeconds(60), r => Reinforce(r, Monster(1042).At(15, 25), Monster(1043).At(18, 7), Monster(1045).At(17, 22)))
                .After(TimeSpan.FromSeconds(90), r => Reinforce(r, Monster(1042).At(5, 23), Monster(1045).At(12, 16)))
                .After(TimeSpan.FromSeconds(120), r => Reinforce(r, Monster(1042).At(12, 10), Monster(1045).At(20, 10), Monster(1045).At(19, 19)))
                .After(TimeSpan.FromSeconds(150), r => Reinforce(r, Monster(1042).At(16, 13), Monster(1045).At(9, 18), Monster(1045).At(10, 24)))
                .After(TimeSpan.FromSeconds(180), r => Reinforce(r, Monster(1042).At(16, 13), Monster(1043).At(16, 27), Monster(1045).At(11, 7), Monster(1045).At(15, 6))))
            .OnClockOut(r => r.Dismiss(1042, 1043, 1045).OpenDoor(siegeBack));

        var (_, trapBack) = northPath.Connect(new(16, 1), trapLever, new(8, 30), locked: false, backLocked: true);
        northPath.Spawn(Monster(1042).At(19, 8).Bonus(), Monster(1042).At(21, 16));

        trapLever.OnEnter(r => r.Dialog(9492))
            .OnCleared(r => r.OpenDoor(trapBack, brokenLeverNorth).Dialog(9493));
        trapLever.Lever(new(6, 6)).OnUse(r => r.Spawn(
            Monster(1043).At(20, 26).Bonus()
                .OnFirstKill(r => r.Spawn(Pack(1045, (19, 10), (23, 24), (9, 25)))),
            Monster(1042).At(5, 13)));

        var (ambushOut, _) = ambush.Connect(new(16, 1), houndPath, new(16, 38), backLocked: false);
        ambush.Spawn(
                Monster(1045).At(21, 14).Bonus().OnDeath(r => r.Spawn(Monster(1042).At(12, 5), Monster(1043).At(15, 8))),
                Monster(1045).At(12, 5))
            .OnCleared(r => r.OpenDoor(ambushBack, ambushOut).Say(Game18NConstString.QuickMissionComplete));

        houndPath.Connect(new(16, 1), eastCrossing, new(8, 30), locked: false);
        houndPath.Spawn(Monster(1045).At(15, 17).Bonus(), Monster(1045).At(16, 3));

        eastCrossing.Connect(new(29, 24), eastPath, new(2, 16), locked: false);
        var (_, secondAmbushBack) = eastCrossing.Connect(new(23, 2), secondAmbush, new(16, 38), locked: false, backLocked: true);
        eastCrossing.Spawn(
            Monster(1045).At(22, 19).Bonus(),
            Monster(1045).At(24, 15),
            Monster(1045).At(8, 14),
            Monster(1045).At(23, 7),
            Monster(1045).At(11, 24));

        var (secondAmbushOut, lastLeverBack) = secondAmbush.Connect(new(16, 1), lastLever, new(8, 30));
        secondAmbush.Spawn(
                Monster(1045).At(14, 29).Bonus()
                    .OnFirstKill(r => r.Spawn(Monster(1042).At(13, 28)))
                    .OnDeath(r => r.Spawn(Monster(1043).At(13, 23), Monster(1042).At(17, 21))),
                Monster(1045).At(12, 27))
            .OnCleared(r => r.OpenDoor(secondAmbushBack, secondAmbushOut).Say(Game18NConstString.QuickMissionComplete));

        var (eastPathOut, sealRoomBack) = eastPath.Connect(new(38, 16), sealRoom, new(1, 7));
        eastPath.Spawn(Monster(1042).At(11, 17).Bonus(), Monster(1042).At(34, 18));

        lastLever.Lever(new(7, 6)).OnUse(r => r.Spawn(
            Monster(1045).At(11, 19).Bonus()
                .OnFirstKill(r => r.Spawn(Monster(1042).At(10, 14), Monster(1043).At(7, 12))),
            Monster(1045).At(11, 19),
            Monster(1045).At(14, 6),
            Monster(1045).At(23, 13)));
        lastLever.OnCleared(r => r
            .OpenDoor(lastLeverBack)
            .Unlock(eastPathOut)
            .Say(Game18NConstString.DoorOpenedSomewhere));

        var (sealRoomOut, _) = sealRoom.Connect(new(29, 24), brokenSeal, new(1, 7), backLocked: false);
        sealRoom.Spawn(Protectors((22, 11), (11, 25), (12, 24), (21, 30), (21, 27), (21, 24), (21, 21), (21, 17)))
            .OnEnter(r => r.Dialog(9495))
            .OnDialogClosed(9495, r => r
                .Spawn(Monster(1049).At(26, 13).Bonus())
                .Spawn(Pack(1049, (12, 11), (22, 26), (13, 26), (17, 10), (14, 26)))
                .Spawn(Pack(2010, (14, 8), (10, 14), (7, 24), (15, 25), (19, 8), (12, 19), (17, 12), (24, 8))))
            .OnCleared(r => r.OpenDoor(sealRoomBack, sealRoomOut).Dialog(9496));

        brokenSeal.OnEnter(r => r.Dialog(9497));
        brokenSeal.Exit(new(29, 24), locked: false);
    }

    private static INpc[] Protectors(params (short X, short Y)[] cells) =>
        cells.Select(cell => Npc(2009).At(cell.X, cell.Y).Ally()).ToArray();

    private static void Reinforce(RoomEvent room, params IMonster[] monsters) =>
        room.Spawn(monsters).Say(Game18NConstString.EnemiesReinforcements);
}

return new TimeSpace81();
