public class TimeSpace9 : TimeSpaceScript
{
    public TimeSpace9() : base(9, LanguageKey.TIMESPACE_9_TITLE)
    {
        Levels(18, 99);
        MonsterLevel(105, 12);
        MonsterLevel(106, 20);
        MonsterLevel(108, 15);
        MonsterLevel(109, 21);
        Start(8, 8);
        Requires(1012, 1);
        RequiresCleared(6);
        Lives(4);
        Clock(TimeSpan.FromSeconds(500));
        Objective(ObjectiveKind.KillMonster, 109, 1);
        Draw(162, 1);
        Draw(168, 1);
        Draw(174, 1);
        Special(1016, 1);
        Reward(721, 1);
        Reputation(270);

        var entrance = Room(4014, 3, 2);
        var picket = Room(4004, 4, 2);
        var hall = Room(4004, 5, 2);
        var junction = Room(4000, 6, 2);
        var eastHall = Room(4004, 7, 2);
        var eastLever = Room(4016, 8, 2);
        var shaft = Room(4006, 6, 3);
        var lowerShaft = Room(4006, 6, 4);
        var crossroads = Room(4012, 6, 5);
        var southHall = Room(4006, 6, 6);
        var southLever = Room(4013, 6, 7);
        var gallery = Room(4005, 7, 5);
        var farGallery = Room(4005, 8, 5);
        var galleryLever = Room(4016, 9, 5);
        var westHall = Room(4005, 5, 5);
        var westJunction = Room(4002, 4, 5);
        var northLever = Room(4015, 4, 4);
        var westGallery = Room(4000, 3, 5);
        var westLever = Room(4014, 2, 5);
        var descent = Room(4006, 3, 6);
        var lowerDescent = Room(4010, 3, 7);
        var antechamber = Room(4005, 4, 7);
        var den = Room(2102, 5, 7);

        entrance.Connect(new(17, 9), picket, new(0, 9), locked: false, backLocked: true);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        var (picketToHall, _) = picket.Connect(new(17, 9), hall, new(0, 9), backLocked: false);
        picket.OnEnter(r => r.Dialog(6175).Say(LanguageKey.TIMESPACE_MINERS_PROTESTING))
            .OnDialogClosed(6175, r => r
                .Spawn(Monster(105).At(6, 8), Monster(105).At(3, 10))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(picketToHall)
                .Say(Game18NConstString.QuickMissionComplete));

        var (_, junctionToHall) = hall.Connect(new(17, 9), junction, new(0, 9), locked: false, backLocked: true);
        hall.Spawn(Monster(105).At(15, 10).Level(18), Monster(108).At(9, 9).Level(19), Monster(108).At(1, 8).Level(19));

        var (junctionToEastHall, _) = junction.Connect(new(17, 9), eastHall, new(0, 9), backLocked: false);
        var (junctionToShaft, _) = junction.Connect(new(8, 17), shaft, new(8, 0), backLocked: false);
        junction.OnEnter(r => r.Dialog(6176))
            .OnDialogClosed(6176, r => r
                .Spawn(Monster(105).At(5, 10), Monster(105).At(2, 9))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(junctionToEastHall, junctionToHall)
                .Say(Game18NConstString.QuickMissionComplete));

        var (_, eastLeverToEastHall) = eastHall.Connect(new(17, 9), eastLever, new(0, 9), locked: false, backLocked: true);
        eastHall.Spawn(Monster(105).At(7, 7).Level(18), Monster(105).At(3, 9).Level(18));
        eastHall.OnKills(1, r => r.Spawn(Monster(105).At(14, 9).Level(18)))
            .OnKills(3, r => r.Spawn(Monster(108).At(10, 9).Level(19).Bonus(), Monster(108).At(12, 8).Level(19)));

        eastLever.Lever(new(9, 9)).OnUse(r => r
            .Say(Game18NConstString.NewGoal)
            .Unlock(junctionToShaft));
        eastLever.OnEnter(r => r.Dialog(6177))
            .OnDialogClosed(6177, r => r
                .Spawn(Monster(105).At(5, 10), Monster(105).At(4, 8))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(eastLeverToEastHall)
                .AddTime(TimeSpan.FromSeconds(200))
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete)
                .Say(LanguageKey.TIMESPACE_DEAD_END_TURN_BACK));

        shaft.Connect(new(8, 17), lowerShaft, new(8, 0), locked: false);
        shaft.Spawn(Monster(108).At(10, 10), Monster(108).At(9, 4).Level(19));

        var (_, crossroadsToLowerShaft) = lowerShaft.Connect(new(8, 17), crossroads, new(8, 0), locked: false, backLocked: true);
        lowerShaft.Spawn(Monster(105).At(10, 5).Level(18), Monster(105).At(8, 7).Level(18).Bonus());

        var (crossroadsToGallery, _) = crossroads.Connect(new(17, 9), gallery, new(0, 9), backLocked: false);
        var (crossroadsToSouthHall, southHallToCrossroads) = crossroads.Connect(new(8, 17), southHall, new(8, 0));
        var (crossroadsToWestHall, _) = crossroads.Connect(new(0, 9), westHall, new(17, 9), backLocked: false);
        crossroads.OnEnter(r => r.Dialog(6178).Say(LanguageKey.TIMESPACE_MINERS_PROTESTING))
            .OnDialogClosed(6178, r => r
                .Spawn(Monster(105).At(4, 11), Monster(105).At(4, 9))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(crossroadsToLowerShaft, crossroadsToSouthHall)
                .AddTime(TimeSpan.FromSeconds(150))
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));
        crossroads.OnKills(2, r => r.Spawn(Monster(108).At(8, 10)));

        var (southHallToSouthLever, southLeverToSouthHall) = southHall.Connect(new(8, 17), southLever, new(8, 0));
        southHall.OnEnter(r => r.Dialog(6179))
            .OnDialogClosed(6179, r => r
                .Spawn(Monster(105).At(10, 5), Monster(105).At(7, 5))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(southHallToCrossroads, southHallToSouthLever)
                .Say(Game18NConstString.QuickMissionComplete));
        southHall.OnKills(2, r => r.Spawn(Monster(105).At(8, 10)))
            .OnKills(3, r => r.Spawn(Monster(105).At(10, 16)));

        southLever.Lever(new(9, 9)).OnUse(r => r
            .Say(Game18NConstString.NewGoal)
            .Unlock(crossroadsToGallery));
        southLever.OnEnter(r => r.Dialog(6180))
            .OnDialogClosed(6180, r => r
                .Spawn(Monster(105).At(10, 5).Bonus(), Monster(105).At(8, 5))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(southLeverToSouthHall)
                .AddTime(TimeSpan.FromSeconds(150))
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));
        southLever.OnKills(1, r => r.Spawn(Monster(108).At(10, 8)));

        gallery.Connect(new(17, 9), farGallery, new(0, 9), locked: false);
        gallery.Spawn(Monster(108).At(1, 9).Level(19).Bonus());
        gallery.OnKills(1, r => r.Spawn(Monster(108).At(6, 8).Level(19)));

        var (_, galleryLeverToFarGallery) = farGallery.Connect(new(17, 9), galleryLever, new(0, 9), locked: false, backLocked: true);
        farGallery.Spawn(Monster(105).At(5, 8), Monster(105).At(3, 10).Level(18));
        farGallery.OnKills(1, r => r.Spawn(Monster(108).At(12, 9).Level(19), Monster(108).At(16, 8).Level(19).Bonus()));

        galleryLever.Lever(new(9, 9)).OnUse(r => r.Say(Game18NConstString.NewGoal));
        galleryLever.OnEnter(r => r.Dialog(6181))
            .OnDialogClosed(6181, r => r.Spawn(Monster(108).At(5, 8), Monster(105).At(4, 10)).Objective())
            .OnCleared(r => r
                .Unlock(galleryLeverToFarGallery)
                .AddTime(TimeSpan.FromSeconds(150))
                .Say(Game18NConstString.ADoorHasOpened)
                .Dialog(6182)
                .Unlock(crossroadsToWestHall));

        westHall.Connect(new(0, 9), westJunction, new(17, 9), locked: false, backLocked: true);
        westHall.Spawn(Monster(106).At(4, 7));
        westHall.OnKills(1, r => r.Spawn(Monster(106).At(3, 9)));

        var (westJunctionToNorthLever, northLeverToWestJunction) = westJunction.Connect(new(8, 0), northLever, new(8, 17));
        var (westJunctionToWestGallery, _) = westJunction.Connect(new(0, 9), westGallery, new(17, 9), backLocked: false);
        westJunction.OnEnter(r => r.Dialog(6183))
            .OnDialogClosed(6183, r => r
                .Spawn(Monster(105).At(13, 9), Monster(108).At(8, 7))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(westJunctionToNorthLever)
                .Say(Game18NConstString.QuickMissionComplete));
        westJunction.OnKills(2, r => r.Spawn(Monster(105).At(10, 5)));

        northLever.Lever(new(8, 7)).OnUse(r => r
            .AddTime(TimeSpan.FromSeconds(167))
            .Say(Game18NConstString.NewGoal)
            .Unlock(westJunctionToWestGallery));
        northLever.OnEnter(r => r.Dialog(6184))
            .OnDialogClosed(6184, r => r
                .Spawn(Monster(105).At(7, 12), Monster(105).At(7, 10))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(northLeverToWestJunction)
                .Say(Game18NConstString.QuickMissionComplete));

        var (westGalleryToDescent, _) = westGallery.Connect(new(8, 17), descent, new(8, 0), backLocked: false);
        var (_, westLeverToWestGallery) = westGallery.Connect(new(0, 9), westLever, new(17, 9), locked: false, backLocked: true);
        westGallery.Spawn(Monster(105).At(16, 8), Monster(105).At(14, 9));
        westGallery.OnKills(1, r => r.Spawn(Monster(105).At(3, 9)));

        westLever.Lever(new(7, 7)).OnUse(r => r
            .AddTime(TimeSpan.FromSeconds(142))
            .Say(Game18NConstString.NewGoal)
            .Unlock(westGalleryToDescent));
        westLever.OnEnter(r => r.Dialog(6185))
            .OnDialogClosed(6185, r => r
                .Spawn(Monster(105).At(10, 9), Monster(105).At(8, 8))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(westLeverToWestGallery)
                .Say(Game18NConstString.QuickMissionComplete));
        westLever.OnKills(1, r => r.Spawn(Monster(105).At(13, 9)));

        descent.Connect(new(8, 17), lowerDescent, new(8, 0), locked: false);
        descent.Spawn(Monster(106).At(11, 5));
        descent.OnKills(1, r => r.Spawn(Monster(106).At(8, 10)));

        lowerDescent.Connect(new(17, 9), antechamber, new(0, 9), locked: false);
        lowerDescent.Spawn(Monster(105).At(9, 6).Level(18), Monster(105).At(9, 2).Level(18));

        antechamber.Connect(new(17, 9), den, new(7, 19), locked: false, backLocked: true);
        antechamber.Spawn(
            Monster(105).At(17, 10).Level(18),
            Monster(105).At(15, 9).Level(18),
            Monster(106).At(13, 8).Bonus(),
            Monster(108).At(10, 8).Level(19));

        den.OnKills(5, r => r.Spawn(Monster(109).At(19, 19)));
        den.OnEnter(r => r.Dialog(6187))
            .OnDialogClosed(6187, r => r
                .Spawn(
                    Monster(105).At(29, 19).Bonus(),
                    Monster(105).At(26, 15),
                    Monster(105).At(25, 13),
                    Monster(105).At(10, 19),
                    Monster(105).At(10, 8))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Say(Game18NConstString.QuickMissionComplete)
                .Say(Game18NConstString.NewGoal)
                .Dialog(6188))
            .OnDialogClosed(6188, r => r.Succeed());
    }
}

return new TimeSpace9();
