public class TimeSpace71 : TimeSpaceScript
{
    public TimeSpace71() : base(71, LanguageKey.TIMESPACE_71_TITLE)
    {
        Levels(73, 99);
        MonsterLevel(377, 70);
        Start(16, 16);
        Requires(1012, 8);
        Lives(2);
        Clock(TimeSpan.FromSeconds(1500));
        Objective(ObjectiveKind.KillMonster, 482, 1);
        Draw(1012, 5);
        Draw(1013, 3);
        Draw(2217, 2);
        GoldPerKill(248.2m);
        Reputation(730);

        // Twelve rooms on the same map. There is no way out: the run is won as the great hellhound falls.
        var entrance = Room(2101, 5, 6);
        var firstPassage = Room(2101, 5, 5);
        var secondPassage = Room(2101, 5, 4);
        var hub = Room(2101, 5, 3);
        var eastCrossing = Room(2101, 6, 3);
        var westCrossing = Room(2101, 4, 3);
        var southDen = Room(2101, 4, 4);
        var westDen = Room(2101, 3, 3);
        var northHoldout = Room(2101, 4, 2);
        var southHoldout = Room(2101, 6, 4);
        var leverRoom = Room(2101, 6, 2);
        var lair = Room(2101, 7, 3);

        entrance.Connect(new(20, 5), firstPassage, new(20, 35), locked: false);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        firstPassage.Connect(new(20, 5), secondPassage, new(20, 35), locked: false);
        firstPassage.OnEnter(r => r.Dialog(7128).Say(Game18NConstString.NewGoal));

        var (_, hubSouth) = secondPassage.Connect(new(20, 5), hub, new(20, 35), locked: false, backLocked: true);

        var (hubEast, _) = hub.Connect(new(35, 20), eastCrossing, new(5, 20), backLocked: false);
        var (hubWest, westCrossingEast) = hub.Connect(new(5, 20), westCrossing, new(35, 20));
        hub.OnEnter(r => r.Dialog(7129))
            .OnDialogClosed(7129, r => r
                .Spawn(
                    Monster(377).At(17, 27),
                    Monster(377).At(14, 16),
                    Monster(377).At(22, 5),
                    Monster(377).At(29, 10),
                    Monster(377).At(9, 12),
                    Monster(377).At(31, 23),
                    Monster(377).At(29, 12),
                    Monster(377).At(10, 16).Bonus(),
                    Monster(377).At(10, 10),
                    Monster(377).At(15, 22),
                    Monster(377).At(19, 23),
                    Monster(377).At(27, 18),
                    Monster(377).At(26, 27),
                    Monster(377).At(29, 22),
                    Monster(377).At(24, 20),
                    Monster(377).At(26, 26))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)
                .Say(Game18NConstString.NewGoal))
            .OnCleared(r => r
                .OpenDoor(hubEast, hubSouth, hubWest)
                .Say(Game18NConstString.QuickMissionComplete));

        // Its doors open as the holdouts end: the south one after the north holdout, the north and east
        // ones once the south den, which fills after the south holdout, is cleared.
        var (eastCrossingNorth, leverRoomDoor) = eastCrossing.Connect(new(20, 5), leverRoom, new(20, 35));
        var (eastCrossingEast, _) = eastCrossing.Connect(new(35, 20), lair, new(5, 20), backLocked: false);
        var (eastCrossingSouth, southHoldoutDoor) = eastCrossing.Connect(new(20, 35), southHoldout, new(20, 5));
        eastCrossing.Spawn(
            Monster(377).At(7, 23),
            Monster(377).At(32, 23),
            Monster(377).At(26, 18),
            Monster(377).At(25, 27),
            Monster(377).At(32, 18).Bonus());

        var (westCrossingNorth, northHoldoutDoor) = westCrossing.Connect(new(20, 5), northHoldout, new(20, 35));
        var (westCrossingSouth, _) = westCrossing.Connect(new(20, 35), southDen, new(20, 5), backLocked: false);
        var (westCrossingWest, _) = westCrossing.Connect(new(5, 20), westDen, new(35, 20), backLocked: false);
        westCrossing.OnEnter(r => r.Dialog(7130))
            .OnDialogClosed(7130, r => r
                .Spawn(
                    Monster(377).At(19, 18).Bonus(),
                    Monster(377).At(25, 28),
                    Monster(377).At(13, 5),
                    Monster(377).At(31, 19),
                    Monster(377).At(16, 14),
                    Monster(377).At(21, 11),
                    Monster(377).At(6, 25),
                    Monster(377).At(22, 30),
                    Monster(377).At(27, 32),
                    Monster(377).At(10, 31),
                    Monster(377).At(10, 22))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)
                .Say(Game18NConstString.NewGoal))
            .OnCleared(r => r
                .OpenDoor(westCrossingNorth, westCrossingEast, westCrossingSouth, westCrossingWest)
                .Say(Game18NConstString.QuickMissionComplete));

        // Empty until the south holdout ends.
        southDen.OnCleared(r => r
            .Say(Game18NConstString.QuickMissionComplete)
            .In(eastCrossing)
            .OpenDoor(eastCrossingNorth, eastCrossingEast));

        // A second pack comes as the first one is down.
        westDen.Spawn(
                Monster(377).At(26, 21).Bonus(),
                Monster(377).At(30, 18),
                Monster(377).At(22, 33),
                Monster(377).At(22, 22),
                Monster(377).At(22, 15),
                Monster(377).At(5, 20),
                Monster(377).At(30, 26),
                Monster(377).At(27, 15),
                Monster(377).At(13, 17),
                Monster(377).At(13, 15))
            .OnKills(10, r => r.Spawn(
                Monster(377).At(10, 13),
                Monster(377).At(20, 16),
                Monster(377).At(29, 16),
                Monster(377).At(7, 20),
                Monster(377).At(11, 32),
                Monster(377).At(7, 11),
                Monster(377).At(16, 9),
                Monster(377).At(14, 8),
                Monster(377).At(21, 29),
                Monster(377).At(5, 22),
                Monster(377).At(26, 15),
                Monster(377).At(29, 11)))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r.Say(Game18NConstString.QuickMissionComplete));

        northHoldout.OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(150)))
            .Every(TimeSpan.FromSeconds(30), r => r
                .Spawn(Monster(377).Anywhere().Count(8))
                .Say(Game18NConstString.EnemiesReinforcements), times: 2)
            .Every(TimeSpan.FromSeconds(30), r => r
                .Spawn(Monster(377).Anywhere().Count(16))
                .Say(Game18NConstString.EnemiesReinforcements), from: TimeSpan.FromSeconds(60), times: 3)
            .OnClockOut(r => r
                .Dismiss()
                .OpenDoor(northHoldoutDoor)
                .Say(Game18NConstString.QuickMissionComplete)
                .Say(Game18NConstString.NewGoal)
                .In(eastCrossing)
                .Unlock(eastCrossingSouth));

        southHoldout.OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(200)))
            .Every(TimeSpan.FromSeconds(30), r => r
                .Spawn(Monster(377).Anywhere().Count(8))
                .Say(Game18NConstString.EnemiesReinforcements), times: 4)
            .Every(TimeSpan.FromSeconds(30), r => r
                .Spawn(Monster(377).Anywhere().Count(16))
                .Say(Game18NConstString.EnemiesReinforcements), from: TimeSpan.FromSeconds(120), times: 3)
            .OnClockOut(r => r
                .Dismiss()
                .OpenDoor(southHoldoutDoor)
                .Say(Game18NConstString.QuickMissionComplete)
                .Say(Game18NConstString.NewGoal)
                .In(southDen)
                .Spawn(
                    Monster(377).At(22, 30),
                    Monster(377).At(27, 7),
                    Monster(377).At(15, 9),
                    Monster(377).At(5, 19),
                    Monster(377).At(35, 28),
                    Monster(377).At(22, 6),
                    Monster(377).At(12, 32),
                    Monster(377).At(18, 5),
                    Monster(377).At(11, 32),
                    Monster(377).At(34, 17).Bonus(),
                    Monster(377).At(22, 8),
                    Monster(377).At(25, 10),
                    Monster(377).At(31, 28))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES));

        // Its lever brings the pack.
        leverRoom.Lever(new(20, 20))
            .OnUse(r => r
                .Spawn(
                    Monster(377).At(21, 14),
                    Monster(377).At(29, 29),
                    Monster(377).At(15, 30),
                    Monster(377).At(21, 15).Bonus(),
                    Monster(377).At(24, 7),
                    Monster(377).At(11, 25),
                    Monster(377).At(14, 19),
                    Monster(377).At(24, 26),
                    Monster(377).At(22, 26),
                    Monster(377).At(9, 24),
                    Monster(377).At(15, 29),
                    Monster(377).At(27, 33),
                    Monster(377).At(25, 30),
                    Monster(377).At(7, 26),
                    Monster(377).At(8, 24))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)
                .Say(Game18NConstString.NewGoal));
        leverRoom.OnCleared(r => r
            .OpenDoor(leverRoomDoor)
            .Say(Game18NConstString.QuickMissionComplete));

        // The pack is there as the lair is first entered.
        lair.OnEnter(r => r
                .Spawn(
                    Monster(377).At(21, 21),
                    Monster(377).At(6, 30),
                    Monster(377).At(30, 24),
                    Monster(377).At(9, 27),
                    Monster(377).At(15, 5),
                    Monster(377).At(34, 26).Bonus(),
                    Monster(377).At(17, 26),
                    Monster(377).At(12, 29),
                    Monster(482).At(19, 19).OnDeath(d => d.Succeed()))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r.Say(Game18NConstString.QuickMissionComplete));
    }
}

return new TimeSpace71();
