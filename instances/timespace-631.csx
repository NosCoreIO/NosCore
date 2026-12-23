public class TimeSpace631 : TimeSpaceScript
{
    public TimeSpace631() : base(631, LanguageKey.TIMESPACE_631_TITLE)
    {
        Levels(47, 99);
        Start(8, 12);
        Requires(1012, 1);
        Lives(2);
        Clock(TimeSpan.FromSeconds(600));
        Objective(ObjectiveKind.UseObject, 1182, 3);

        var entrance = Room(4416, 6, 6);
        var corridor = Room(4409, 5, 6);
        var crossroads = Room(4402, 4, 6);
        var southRoom = Room(4406, 4, 7);
        var southCrossing = Room(4401, 3, 7);
        var lowerRoom = Room(4410, 3, 8);
        var leverRoom = Room(4407, 2, 7);
        var westCrossing = Room(4404, 2, 6);
        var westRoom = Room(4411, 1, 6);
        var holdout = Room(4408, 2, 5);
        var northCrossing = Room(4403, 3, 5);
        var northEastRoom = Room(4405, 4, 5);
        var northRoom = Room(4410, 3, 4);

        entrance.Portal(new(1, 12), corridor, new(23, 11), locked: false);

        corridor.Portal(new(23, 11), entrance, new(1, 12), locked: false);
        corridor.Portal(new(1, 11), crossroads, new(23, 12), locked: false);

        crossroads.Portal(new(12, 1), northEastRoom, new(12, 23), locked: false);
        crossroads.Portal(new(23, 12), corridor, new(1, 11), locked: false);
        crossroads.Portal(new(12, 23), southRoom, new(12, 1), locked: false);

        var southRoomToCrossroads = southRoom.Portal(new(12, 1), crossroads, new(12, 23));
        var southRoomToSouthCrossing = southRoom.Portal(new(1, 12), southCrossing, new(23, 11));

        southCrossing.Portal(new(23, 11), southRoom, new(1, 12), locked: false);
        southCrossing.Portal(new(12, 23), lowerRoom, new(12, 1), locked: false);
        southCrossing.Portal(new(1, 11), leverRoom, new(23, 12), locked: false);

        lowerRoom.Portal(new(12, 1), southCrossing, new(12, 23), locked: false);
        lowerRoom.Exit(new(12, 23), locked: false);
        var lowerSculpture = lowerRoom.Sculpture(new(12, 19), 1182, 1183);

        var leverRoomToWestCrossing = leverRoom.Portal(new(12, 1), westCrossing, new(12, 23));
        var leverRoomToSouthCrossing = leverRoom.Portal(new(23, 12), southCrossing, new(1, 11));
        var eastLever = leverRoom.Lever(new(8, 12));
        var northLever = leverRoom.Lever(new(11, 16));

        westCrossing.Portal(new(12, 1), holdout, new(12, 23), locked: false);
        westCrossing.Portal(new(12, 23), leverRoom, new(12, 1), locked: false);
        westCrossing.Portal(new(1, 12), westRoom, new(23, 11), locked: false);

        var westRoomToWestCrossing = westRoom.Portal(new(23, 11), westCrossing, new(1, 12));
        westRoom.Exit(new(1, 11), locked: false);
        var westSculpture = westRoom.Sculpture(new(12, 12), 1182, 1183);

        var holdoutToNorthCrossing = holdout.Portal(new(23, 12), northCrossing, new(1, 12));
        var holdoutToWestCrossing = holdout.Portal(new(12, 23), westCrossing, new(12, 1));

        northCrossing.Portal(new(12, 1), northRoom, new(12, 23), locked: false);
        northCrossing.Portal(new(23, 12), northEastRoom, new(1, 12), locked: false);
        northCrossing.Portal(new(1, 12), holdout, new(23, 12), locked: false);

        var northEastRoomToCrossroads = northEastRoom.Portal(new(12, 23), crossroads, new(12, 1));
        var northEastRoomToNorthCrossing = northEastRoom.Portal(new(1, 12), northCrossing, new(23, 12));

        northRoom.Exit(new(12, 1), locked: false);
        northRoom.Portal(new(12, 23), northCrossing, new(12, 1), locked: false);
        var northSculpture = northRoom.Sculpture(new(12, 4), 1182, 1183);

        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        southRoom.Spawn(
            Monster(147).At(16, 12).Bonus().OnDeath(r => r.Spawn(
                    Monster(153).At(7, 12),
                    Monster(150).At(14, 15).OnDeath(r => r.Spawn(
                            Monster(150).At(6, 10),
                            Monster(153).At(11, 15))))),
            Monster(147).At(12, 9),
            Monster(147).At(9, 7))
            .OnCleared(r => r
            .Unlock(southRoomToCrossroads)
            .Unlock(southRoomToSouthCrossing)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.QuickMissionComplete));

        lowerRoom.Spawn(
            Monster(150).At(13, 22).OnDeath(r => r.Spawn(
                    Monster(147).At(6, 8).OnDeath(r => r.Spawn(
                            Monster(147).At(18, 8),
                            Monster(147).At(18, 13),
                            Monster(147).At(19, 11))),
                    Monster(147).At(6, 11),
                    Monster(147).At(6, 14))),
            Monster(153).At(12, 11).Bonus(),
            Monster(150).At(11, 22));
        lowerSculpture.OnUse(r => r.Say(Game18NConstString.NewGoal));

        leverRoom.Spawn(
            Monster(153).At(21, 16).OnDeath(r => r.Spawn(Monster(149).At(15, 5).OnDeath(r => r.Spawn(Monster(149).At(20, 10))))),
            Monster(153).At(17, 17).OnDeath(r => r.Spawn(Monster(149).At(18, 7))),
            Monster(153).At(7, 8).Bonus(),
            Monster(153).At(8, 5));
        eastLever.OnUse(r => r
            .Unlock(leverRoomToSouthCrossing)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.NewGoal));
        northLever.OnUse(r => r
            .Unlock(leverRoomToWestCrossing)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.NewGoal));

        westRoom.Spawn(
            Monster(147).At(15, 12).OnDeath(r => r.Spawn(Monster(150).At(22, 11).OnDeath(r => r.Spawn(
                            Monster(153).At(9, 8).OnDeath(r => r.Spawn(Monster(150).At(5, 11))),
                            Monster(153).At(10, 16),
                            Monster(153).At(16, 8),
                            Monster(153).At(16, 16))))),
            Monster(147).At(15, 11),
            Monster(147).At(10, 12),
            Monster(147).At(10, 11).Bonus())
            .OnCleared(r => r
            .Unlock(westRoomToWestCrossing)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.QuickMissionComplete));
        westSculpture.OnUse(r => r.Say(Game18NConstString.NewGoal));

        holdout.OnEnter(r => r
            .StartRoomClock(TimeSpan.FromSeconds(140))
            .Say(Game18NConstString.EnemiesReinforcements)
            .Spawn(
            Monster(147).At(20, 8),
            Monster(147).At(10, 12),
            Monster(149).At(17, 19))
            .After(TimeSpan.FromSeconds(30), r => r
                .Say(Game18NConstString.EnemiesReinforcements)
                .Spawn(
                Monster(147).At(19, 5),
                Monster(147).At(18, 12),
                Monster(149).At(5, 18)))
            .After(TimeSpan.FromSeconds(60), r => r
                .Say(Game18NConstString.EnemiesReinforcements)
                .Spawn(
                Monster(147).At(14, 10),
                Monster(147).At(16, 17),
                Monster(149).At(5, 14)))
            .After(TimeSpan.FromSeconds(90), r => r
                .Say(Game18NConstString.EnemiesReinforcements)
                .Spawn(
                Monster(147).At(6, 20),
                Monster(147).At(17, 10),
                Monster(149).At(11, 14)))
            .After(TimeSpan.FromSeconds(120), r => r
                .Say(Game18NConstString.EnemiesReinforcements)
                .Spawn(
                Monster(147).At(9, 19),
                Monster(147).At(11, 14),
                Monster(149).At(20, 16),
                Monster(153).At(8, 17),
                Monster(153).At(19, 13),
                Monster(153).At(7, 19),
                Monster(153).At(17, 12)))
            .After(TimeSpan.FromSeconds(140), r => r
                .Dismiss(147)
                .Dismiss(149)
                .Dismiss(153)
                .Unlock(holdoutToWestCrossing)
                .Unlock(holdoutToNorthCrossing)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete)
                .Say(Game18NConstString.NewGoal)
                .StopRoomClock()));

        northEastRoom.Spawn(
            Monster(150).At(6, 15).Bonus().OnDeath(r => r.Spawn(Monster(147).At(9, 18))),
            Monster(147).At(5, 9),
            Monster(147).At(5, 11),
            Monster(147).At(11, 19))
            .OnCleared(r => r
            .Unlock(northEastRoomToNorthCrossing)
            .Unlock(northEastRoomToCrossroads)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.QuickMissionComplete));

        northRoom.Spawn(
            Monster(147).At(17, 16),
            Monster(150).At(13, 1).Bonus(),
            Monster(150).At(10, 1).OnDeath(r => r.Spawn(Monster(153).At(8, 4))),
            Monster(147).At(6, 14).OnDeath(r => r.Spawn(
                    Monster(153).At(12, 6),
                    Monster(153).At(16, 4))));
        northSculpture.OnUse(r => r.Say(Game18NConstString.NewGoal));
    }
}

return new TimeSpace631();
