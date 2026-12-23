public class TimeSpace13 : TimeSpaceScript
{
    public TimeSpace13() : base(13, LanguageKey.TIMESPACE_13_TITLE)
    {
        Levels(23, 99);
        Start(11, 11);
        Requires(1012, 2);
        Lives(2);
        KillAllMonsters();
        ProtectNpc(announcesFall: true);
        Clock(TimeSpan.FromSeconds(200));
        Draw(223, 1);
        Draw(230, 1);
        Draw(231, 1);
        Draw(232, 1);
        Draw(233, 1);
        Special(1032, 2);
        Reward(507, 1);
        Reward(1087, 1);
        Reputation(230);

        var room1 = Room(4100, 0, 9);
        var room2 = Room(4101, 1, 9);
        var room3 = Room(4102, 2, 9);
        var room4 = Room(4103, 3, 9);
        var room5 = Room(4111, 4, 9);
        var room6 = Room(4106, 3, 8);
        var room7 = Room(4112, 4, 8);
        var room8 = Room(4107, 2, 8);
        var room9 = Room(4108, 2, 7);
        var room10 = Room(4110, 2, 6);

        room1.Connect(new(28, 15), room2, new(1, 14), locked: false);
        room2.Connect(new(28, 15), room3, new(1, 14), locked: false, backLocked: true);
        var (room3ToRoom4, _) = room3.Connect(new(28, 14), room4, new(1, 15));
        var (room4ToRoom6, _) = room4.Connect(new(14, 1), room6, new(14, 28), backLocked: false);
        var (room4ToRoom5, _) = room4.Connect(new(28, 15), room5, new(1, 15), backLocked: false);
        var (_, room7ToRoom6) = room6.Connect(new(28, 15), room7, new(1, 15), locked: false, backLocked: true);
        var (room6ToRoom8, _) = room6.Connect(new(1, 15), room8, new(28, 15), backLocked: false);
        room8.Connect(new(14, 1), room9, new(14, 28), locked: false);
        var (room9ToRoom10, _) = room9.Connect(new(14, 5), room10, new(14, 28), backLocked: false);

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.OnEnter(r => r.Dialog(6070));

        room3.Spawn(
            Monster(56).At(20, 17).Bonus(),
            Monster(56).At(17, 10),
            Monster(56).At(6, 14));
        room3.OnEnter(r => r
                .Objective(LanguageKey.TIMESPACE_GOAL_ENEMIES_DRAWING_NEAR))
            .OnCleared(r => r
                .OpenDoor(room3ToRoom4)
                .Say(Game18NConstString.QuickMissionComplete));

        room4.Spawn(
            Monster(15).At(16, 14).Bonus(),
            Monster(58).At(13, 17),
            Monster(15).At(10, 12));
        room4.OnEnter(r => r
                .Objective(LanguageKey.TIMESPACE_GOAL_ENEMIES_DRAWING_NEAR))
            .OnCleared(r => r
                .OpenDoor(room4ToRoom5, room4ToRoom6)
                .Say(Game18NConstString.QuickMissionComplete));

        room5.OnEnter(r => r.Say(LanguageKey.TIMESPACE_ONLY_TRACES_OF_FIGHTING));

        room7.Spawn(
            Monster(136).At(19, 22).Bonus(),
            Monster(136).At(15, 12),
            Monster(15).At(8, 14));
        room7.OnEnter(r => r
                .Objective(LanguageKey.TIMESPACE_GOAL_ENEMIES_DRAWING_NEAR))
            .OnCleared(r => r
                .OpenDoor(room7ToRoom6)
                .AddTime(TimeSpan.FromSeconds(70))
                .Say(Game18NConstString.QuickMissionComplete)
                .Unlock(room6ToRoom8));

        room8.Spawn(Npc(336).At(14, 16));
        room8.OnEnter(r => r.Dialog(6071));

        room9.Lever(new(14, 15)).OnUse(r => r.OpenDoor(room9ToRoom10));
        room9.OnEnter(r => r.Dialog(6072));

        room10.Spawn(Npc(317).At(14, 14).Protected());
        room10.OnEnter(r => r.Dialog(6073).Say(LanguageKey.TIMESPACE_FOUND_GUARD_BOB))
            .OnDialogClosed(6073, r => r
                .Spawn(
                    Monster(57).At(22, 14),
                    Monster(57).At(10, 9).OnDeath(r => r
                        .Spawn(
                            Monster(57).At(10, 19).OnDeath(r => r.Spawn(Monster(58).At(20, 15))),
                            Monster(57).At(14, 8).OnDeath(r => r.Spawn(Monster(58).At(9, 16))))),
                    Monster(57).At(8, 13))
                .Objective(LanguageKey.TIMESPACE_GOAL_SAVE_BOB))
            .OnCleared(r => r
                .Say(Game18NConstString.QuickMissionComplete)
                .CompleteKillAll()
                .Say(Game18NConstString.NewGoal)
                .Dialog(6074)
                .Succeed());
    }
}

return new TimeSpace13();
