public class TimeSpace630 : TimeSpaceScript
{
    public TimeSpace630() : base(630, LanguageKey.TIMESPACE_630_TITLE)
    {
        Levels(47, 99);
        Start(12, 8);
        Requires(1012, 1);
        Lives(2);
        Clock(TimeSpan.FromSeconds(500));
        Objective(ObjectiveKind.UseObject, 1182, 3);

        var entrance = Room(4414, 5, 6);
        var corridor = Room(4409, 6, 6);
        var crossroads = Room(4400, 7, 6);
        var northRoom = Room(4410, 7, 5);
        var eastCorridor = Room(4409, 8, 6);
        var southRoom = Room(4413, 7, 7);
        var eastCrossing = Room(4401, 9, 6);
        var holdout = Room(4406, 10, 6);
        var southPassage = Room(4412, 9, 7);
        var lowerCrossing = Room(4403, 9, 8);
        var leverRoom = Room(4416, 10, 8);
        var westRoom = Room(4409, 8, 8);

        entrance.Portal(new(23, 12), corridor, new(1, 11), locked: false);

        corridor.Portal(new(23, 11), crossroads, new(1, 12), locked: false);
        corridor.Portal(new(1, 11), entrance, new(23, 12), locked: false);

        crossroads.Portal(new(12, 1), northRoom, new(12, 23), locked: false);
        crossroads.Portal(new(23, 12), eastCorridor, new(1, 11), locked: false);
        crossroads.Portal(new(12, 23), southRoom, new(12, 1), locked: false);
        crossroads.Portal(new(1, 12), corridor, new(23, 11), locked: false);

        northRoom.Exit(new(12, 1), locked: false);
        var northRoomToCrossroads = northRoom.Portal(new(12, 23), crossroads, new(12, 1));
        var northSculpture = northRoom.Sculpture(new(12, 5), 1182, 1183);

        var eastCorridorToEastCrossing = eastCorridor.Portal(new(23, 11), eastCrossing, new(1, 11));
        var eastCorridorToCrossroads = eastCorridor.Portal(new(1, 11), crossroads, new(23, 12));

        var southRoomToCrossroads = southRoom.Portal(new(12, 1), crossroads, new(12, 23));

        eastCrossing.Portal(new(23, 11), holdout, new(1, 12), locked: false);
        eastCrossing.Portal(new(12, 23), southPassage, new(11, 1), locked: false);
        eastCrossing.Portal(new(1, 11), eastCorridor, new(23, 11), locked: false);

        holdout.Exit(new(12, 1), locked: false);
        var holdoutToEastCrossing = holdout.Portal(new(1, 12), eastCrossing, new(23, 11));
        var holdoutSculpture = holdout.Sculpture(new(12, 5), 1182, 1183);

        southPassage.Portal(new(11, 1), eastCrossing, new(12, 23));
        var southPassageToLowerCrossing = southPassage.Portal(new(11, 23), lowerCrossing, new(12, 1));

        lowerCrossing.Portal(new(12, 1), southPassage, new(11, 23), locked: false);
        lowerCrossing.Portal(new(23, 12), leverRoom, new(1, 12), locked: false);
        lowerCrossing.Portal(new(1, 12), westRoom, new(23, 11), locked: false);

        var leverRoomToLowerCrossing = leverRoom.Portal(new(1, 12), lowerCrossing, new(23, 12));
        var lever = leverRoom.Lever(new(12, 12));

        var westRoomToLowerCrossing = westRoom.Portal(new(23, 11), lowerCrossing, new(1, 12));
        westRoom.Exit(new(1, 11), locked: false);
        var westSculpture = westRoom.Sculpture(new(5, 12), 1182, 1183);

        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        northRoom.Spawn(Monster(147).At(10, 14).Bonus().OnDeath(r => r.Spawn(Monster(147).At(16, 11).OnDeath(r => r.Spawn(
                            Monster(150).At(7, 5).OnDeath(r => r.Spawn(
                                    Monster(147).At(8, 11),
                                    Monster(150).At(17, 5))),
                            Monster(147).At(12, 11))))))
            .OnCleared(r => r
            .Unlock(northRoomToCrossroads)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.QuickMissionComplete));
        northSculpture.OnUse(r => r.Say(Game18NConstString.NewGoal));

        eastCorridor.Spawn(Monster(153).At(13, 9).Bonus().OnDeath(r => r.Spawn(
                    Monster(153).At(13, 15),
                    Monster(149).At(17, 12))))
            .OnCleared(r => r
            .Unlock(eastCorridorToEastCrossing)
            .Unlock(eastCorridorToCrossroads)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.QuickMissionComplete));

        southRoom.Spawn(
            Monster(153).At(17, 16),
            Monster(153).At(18, 16).Bonus(),
            Monster(150).At(12, 16),
            Monster(153).At(8, 15),
            Monster(153).At(7, 15))
            .OnCleared(r => r
            .Unlock(southRoomToCrossroads)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.QuickMissionComplete));

        holdout.OnEnter(r => r
            .StartRoomClock(TimeSpan.FromSeconds(150))
            .Say(Game18NConstString.EnemiesReinforcements)
            .Spawn(
            Monster(147).At(5, 15),
            Monster(147).At(9, 9),
            Monster(147).At(7, 17),
            Monster(150).At(10, 9))
            .After(TimeSpan.FromSeconds(30), r => r
                .Say(Game18NConstString.EnemiesReinforcements)
                .Spawn(
                Monster(147).At(17, 15),
                Monster(147).At(19, 10),
                Monster(147).At(14, 9),
                Monster(150).At(7, 17)))
            .After(TimeSpan.FromSeconds(60), r => r
                .Say(Game18NConstString.EnemiesReinforcements)
                .Spawn(
                Monster(147).At(10, 7),
                Monster(147).At(12, 17),
                Monster(147).At(9, 11),
                Monster(150).At(7, 5)))
            .After(TimeSpan.FromSeconds(90), r => r
                .Say(Game18NConstString.EnemiesReinforcements)
                .Spawn(
                Monster(147).At(13, 17),
                Monster(147).At(18, 9),
                Monster(147).At(18, 7),
                Monster(150).At(15, 5)))
            .After(TimeSpan.FromSeconds(120), r => r
                .Say(Game18NConstString.EnemiesReinforcements)
                .Spawn(
                Monster(147).At(9, 19),
                Monster(147).At(13, 16),
                Monster(147).At(19, 15),
                Monster(150).At(15, 11),
                Monster(153).At(16, 12),
                Monster(153).At(5, 6)))
            .After(TimeSpan.FromSeconds(150), r => r
                .Dismiss(147)
                .Dismiss(150)
                .Dismiss(153)
                .Unlock(holdoutToEastCrossing)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete)
                .Say(Game18NConstString.NewGoal)
                .StopRoomClock()));
        holdoutSculpture.OnUse(r => r.Say(Game18NConstString.NewGoal));

        southPassage.Spawn(
            Monster(147).At(8, 12).Bonus(),
            Monster(147).At(7, 11).OnDeath(r => r.Spawn(Monster(147).At(14, 12))))
            .OnCleared(r => r
            .Unlock(southPassageToLowerCrossing)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.QuickMissionComplete));

        leverRoom.OnCleared(r => r
            .Unlock(leverRoomToLowerCrossing)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.QuickMissionComplete));
        lever.OnUse(r => r
            .Say(Game18NConstString.NewGoal)
            .Spawn(
            Monster(60).At(16, 15),
            Monster(60).At(16, 13),
            Monster(60).At(16, 11),
            Monster(60).At(15, 10),
            Monster(60).At(14, 17).Bonus(),
            Monster(60).At(14, 15),
            Monster(60).At(14, 9),
            Monster(60).At(13, 9),
            Monster(60).At(11, 17),
            Monster(60).At(11, 8),
            Monster(60).At(9, 17),
            Monster(60).At(9, 16),
            Monster(60).At(9, 8),
            Monster(60).At(8, 14),
            Monster(60).At(8, 10),
            Monster(60).At(6, 17),
            Monster(60).At(6, 16),
            Monster(60).At(6, 14),
            Monster(60).At(6, 12),
            Monster(60).At(6, 10),
            Monster(60).At(5, 14)));

        westRoom.Spawn(
            Monster(149).At(10, 17).Bonus(),
            Monster(149).At(10, 6),
            Monster(149).At(7, 15),
            Monster(149).At(7, 7));
        westSculpture.OnUse(r => r
            .Unlock(westRoomToLowerCrossing)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.NewGoal));
    }
}

return new TimeSpace630();
