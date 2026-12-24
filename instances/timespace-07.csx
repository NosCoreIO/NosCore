public class TimeSpace7 : TimeSpaceScript
{
    public TimeSpace7() : base(7, LanguageKey.TIMESPACE_7_TITLE)
    {
        Levels(16, 99);
        Start(11, 11);
        Requires(1012, 1);
        Lives(2);
        Clock(TimeSpan.FromSeconds(300));
        Objective(ObjectiveKind.UseObject, 1055, 2);
        Draw(7, 1);
        Draw(1073, 1);
        Special(1015, 2);
        Reward(2034, 1);
        Reputation(160);

        var room1 = Room(4100, 0, 8);
        var room2 = Room(4100, 1, 8);
        var room3 = Room(4101, 1, 9);
        var room4 = Room(4102, 2, 9);
        var room5 = Room(4103, 3, 9);
        var room6 = Room(4106, 4, 9);
        var room7 = Room(4106, 4, 8);
        var room8 = Room(4113, 5, 8);
        var room9 = Room(4113, 4, 10);
        var room10 = Room(4106, 5, 10);
        var room11 = Room(4100, 5, 9);

        room1.Connect(new(28, 15), room2, new(1, 15), locked: false);
        room2.Connect(new(14, 28), room3, new(14, 1), locked: false);
        room3.Connect(new(28, 15), room4, new(1, 14), locked: false);
        room4.Connect(new(28, 14), room5, new(1, 15), locked: false);
        room5.Connect(new(28, 15), room6, new(1, 15), locked: false);
        var (_, room7ToRoom6) = room6.Connect(new(14, 1), room7, new(14, 28), locked: false, backLocked: true);
        var (room6ToRoom11, _) = room6.Connect(new(28, 15), room11, new(1, 15), backLocked: false);
        var (_, room9ToRoom6) = room6.Connect(new(14, 28), room9, new(14, 1), locked: false, backLocked: true);
        var (room7ToRoom8, room8ToRoom7) = room7.Connect(new(28, 15), room8, new(1, 15));
        var (_, room10ToRoom9) = room9.Connect(new(28, 15), room10, new(1, 15), locked: false, backLocked: true);
        room11.Exit(new(28, 15), locked: false);

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.OnEnter(r => r.Dialog(6030));

        room3.Spawn(
            Monster(63).At(8, 10).Bonus().OnDeath(r => r
                .Spawn(Monster(63).At(18, 11).OnDeath(r => r.Spawn(Monster(98).At(22, 15))))),
            Monster(98).At(7, 16).OnDeath(r => r.Spawn(Monster(98).At(18, 18))));

        room4.Spawn(
            Monster(55).At(14, 8).OnDeath(r => r.Spawn(Monster(55).At(25, 16))),
            Monster(55).At(10, 19).Bonus(),
            Monster(55).At(10, 9),
            Monster(55).At(4, 17).OnDeath(r => r.Spawn(Monster(55).At(20, 19))));

        room5.Spawn(
            Monster(27).At(12, 16).OnDeath(r => r
                .Spawn(
                    Monster(63).At(10, 13).OnDeath(r => r
                        .Spawn(Monster(63).At(18, 14).Bonus().OnDeath(r => r.Spawn(Monster(63).At(22, 12))))))));

        room6.OnEnter(r => r.Say(Game18NConstString.NewGoal).Dialog(6031));

        room7.Spawn(
            Monster(97).At(22, 17),
            Monster(97).At(16, 16).OnDeath(r => r
                .Spawn(Monster(97).At(8, 15).OnDeath(r => r.Spawn(Monster(130).At(20, 17))))));
        room7.OnEnter(r => r
                .Objective(LanguageKey.TIMESPACE_GOAL_CAREFUL_MONSTERS_IN_SIGHT))
            .OnCleared(r => r
                .OpenDoor(room7ToRoom8)
                .AddTime(TimeSpan.FromSeconds(100))
                .Say(Game18NConstString.QuickMissionComplete));

        room8.Sculpture(new(15, 17), 1055, 1056).OnUse(r => r
            .Say(Game18NConstString.ObjectHasBeenMoved)
            .Say(Game18NConstString.NewGoal)
            .Dialog(6034, standStill: true)
            .Objective(LanguageKey.TIMESPACE_GOAL_CAREFUL_MONSTERS_IN_SIGHT)
            .Spawn(
                Monster(27).At(14, 12).OnDeath(r => r
                    .Spawn(Monster(27).At(18, 15).OnDeath(r => r.Spawn(Monster(130).At(18, 19), Monster(130).At(23, 15))))),
                Monster(27).At(11, 15)));
        room8.OnEnter(r => r.Dialog(6033))
            .OnCleared(r => r
                .OpenDoor(room8ToRoom7)
                .AddTime(TimeSpan.FromSeconds(100))
                .Say(Game18NConstString.QuickMissionComplete)
                .Unlock(room7ToRoom6));

        room9.Spawn(
            Monster(63).At(21, 10),
            Monster(63).At(10, 11).OnDeath(r => r.Spawn(Monster(63).At(22, 17))));
        room9.OnEnter(r => r
                .Objective(LanguageKey.TIMESPACE_GOAL_CAREFUL_MONSTERS_IN_SIGHT))
            .OnCleared(r => r
                .OpenDoor(room9ToRoom6)
                .AddTime(TimeSpan.FromSeconds(50))
                .Say(Game18NConstString.QuickMissionComplete));

        room10.Sculpture(new(15, 15), 1055, 1056).OnUse(r => r
            .Say(Game18NConstString.ObjectHasBeenMoved)
            .Say(Game18NConstString.NewGoal)
            .Dialog(6035, standStill: true)
            .Objective(LanguageKey.TIMESPACE_GOAL_ENEMIES_COMING)
            .Spawn(
                Monster(130).At(13, 17).OnDeath(r => r.Spawn(Monster(130).At(20, 12))),
                Monster(130).At(10, 20)));
        room10.OnEnter(r => r.Dialog(6033))
            .OnCleared(r => r
                .OpenDoor(room10ToRoom9)
                .AddTime(TimeSpan.FromSeconds(100))
                .Say(Game18NConstString.QuickMissionComplete)
                .Unlock(room6ToRoom11));

        room11.OnEnter(r => r.Say(Game18NConstString.NewGoal).Dialog(6036));
    }
}

return new TimeSpace7();
