public class TimeSpace670 : TimeSpaceScript
{
    public TimeSpace670() : base(670, LanguageKey.TIMESPACE_670_TITLE)
    {
        Levels(80, 99);
        Start(24, 20);
        Lives(3);
        Clock(TimeSpan.FromMinutes(20));
        Reputation(2400);
        Objective(ObjectiveKind.KillMonster, 2060, 1);
        Objective(ObjectiveKind.Conversation, [9612, 9613, 9614, 9615], 4);

        var entrance = Room(4680, 1, 5);
        var hall = Room(4680, 2, 5);
        var guardPost = Room(4680, 3, 5);
        var barracks = Room(4681, 4, 5);
        var northCamp = Room(4680, 4, 6);
        var corridor = Room(4680, 4, 7);
        var southCamp = Room(4682, 4, 8);
        var approach = Room(4680, 3, 8);
        var sealChamber = Room(4683, 2, 8);

        entrance.Connect(new(45, 22), hall, new(4, 22), locked: false);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        hall.Connect(new(45, 22), guardPost, new(4, 22), locked: false);
        hall.OnEnter(r => r.Dialog(9610).Say(Game18NConstString.NewGoal));

        var (guardPostOut, _) = guardPost.Connect(new(45, 22), barracks, new(3, 10), backLocked: false);
        guardPost.OnEnter(r => r.Dialog(9611).Say(Game18NConstString.NewGoal))
            .OnDialogClosed(9611, r => r
                .Spawn(
                    Monster(2055).At(38, 11), Monster(2055).At(36, 29), Monster(2055).At(29, 19),
                    Monster(2055).At(27, 39), Monster(2055).At(19, 9), Monster(2055).At(16, 38))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnKills(5, r => r.Spawn(Monster(2055).At(17, 27), Monster(2055).At(18, 19), Monster(2055).At(27, 29)))
            .OnCleared(r => r
                .Unlock(guardPostOut)
                .Say(Game18NConstString.QuickMissionComplete));

        var (_, northCampBack) = barracks.Connect(new(28, 46), northCamp, new(24, 4), locked: false, backLocked: true);
        barracks.Spawn(
            Monster(2055).At(38, 30), Monster(2055).At(35, 17), Monster(2055).At(34, 32), Monster(2055).At(29, 22),
            Monster(2055).At(27, 10), Monster(2055).At(22, 37), Monster(2055).At(17, 30), Monster(2055).At(20, 16),
            Monster(2056).At(17, 40), Monster(2056).At(5, 12), Monster(2056).At(31, 20), Monster(2056).At(15, 36),
            Monster(2056).At(22, 32));

        var (northCampOut, _) = northCamp.Connect(new(23, 40), corridor, new(24, 4), backLocked: false);
        northCamp.OnEnter(r => r.Dialog(9612))
            .OnDialogClosed(9612, r => r
                .Spawn(
                    Monster(2058).At(39, 28), Monster(2058).At(35, 15), Monster(2058).At(28, 35), Monster(2058).At(26, 23),
                    Monster(2058).At(19, 13), Monster(2058).At(15, 34), Monster(2058).At(11, 23),
                    Monster(2056).At(14, 24), Monster(2056).At(41, 35), Monster(2056).At(36, 41), Monster(2056).At(43, 32))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)
                .Say(Game18NConstString.NewGoal))
            .OnCleared(r => r
                .Unlock(northCampBack, northCampOut)
                .Say(Game18NConstString.QuickMissionComplete));

        var (_, southCampBack) = corridor.Connect(new(23, 40), southCamp, new(37, 3), locked: false, backLocked: true);
        corridor.Spawn(
            Monster(2058).At(37, 33), Monster(2058).At(34, 16), Monster(2058).At(24, 24), Monster(2058).At(13, 34),
            Monster(2058).At(12, 17),
            Monster(2056).At(25, 29), Monster(2056).At(10, 9), Monster(2056).At(32, 19), Monster(2056).At(12, 17));

        var (southCampOut, _) = southCamp.Connect(new(3, 30), approach, new(45, 22), backLocked: false);
        southCamp.OnEnter(r => r.Dialog(9613))
            .OnDialogClosed(9613, r => r
                .Spawn(
                    Monster(2056).At(35, 34), Monster(2056).At(31, 17), Monster(2056).At(17, 35), Monster(2056).At(14, 22),
                    Monster(2055).At(31, 25), Monster(2055).At(26, 37), Monster(2055).At(23, 18), Monster(2055).At(12, 28),
                    Monster(2057).At(23, 28),
                    Monster(2058).At(27, 17), Monster(2058).At(37, 17), Monster(2058).At(24, 16), Monster(2058).At(22, 31))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)
                .Say(Game18NConstString.NewGoal))
            .OnCleared(r => r
                .Unlock(southCampBack, southCampOut)
                .Say(Game18NConstString.QuickMissionComplete));

        var (_, sealChamberBack) = approach.Connect(new(4, 22), sealChamber, new(52, 28), locked: false, backLocked: true);
        approach.Spawn(
            Monster(2055).At(38, 29), Monster(2055).At(28, 14), Monster(2055).At(15, 39), Monster(2055).At(14, 21),
            Monster(2056).At(40, 19), Monster(2056).At(30, 37), Monster(2056).At(25, 30), Monster(2056).At(18, 18),
            Monster(2056).At(14, 30),
            Monster(2058).At(44, 21), Monster(2058).At(26, 32), Monster(2058).At(8, 22));

        // The seal falls with the commander's guard still standing; they leave with it.
        sealChamber.ClearedAfter(1, 2060)
            .OnEnter(r => r.Dialog(9614))
            .OnDialogClosed(9614, r => r
                .Spawn(
                    Monster(2060).At(27, 38),
                    Monster(2055).At(36, 33), Monster(2055).At(34, 44), Monster(2055).At(34, 24), Monster(2055).At(28, 18),
                    Monster(2055).At(18, 25), Monster(2055).At(18, 20), Monster(2055).At(17, 43), Monster(2055).At(16, 34),
                    Monster(2056).At(30, 38), Monster(2056).At(26, 25), Monster(2056).At(23, 46), Monster(2056).At(21, 30),
                    Monster(2057).At(28, 42), Monster(2057).At(26, 31),
                    Monster(2058).At(41, 34), Monster(2058).At(27, 30), Monster(2058).At(34, 26), Monster(2058).At(7, 16),
                    Monster(2059).At(25, 38))
                .Objective()
                .Say(Game18NConstString.NewGoal))
            .OnCleared(r => r
                .Dismiss()
                .Unlock(sealChamberBack)
                .Dialog(9615)
                .Say(Game18NConstString.NewGoal))
            .OnDialogClosed(9615, r => r.Say(Game18NConstString.NewGoal).Succeed());
    }
}

return new TimeSpace670();
