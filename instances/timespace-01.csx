public class TimeSpace1 : TimeSpaceScript
{
    public TimeSpace1() : base(1, LanguageKey.TIMESPACE_1_TITLE)
    {
        Levels(5, 99);
        Start(11, 11);
        Lives(2);
        Clock(TimeSpan.FromSeconds(300));
        Draw(2015, 2);
        Draw(2023, 10);
        Special(202, 1);
        Reward(3, 1);
        Reputation(50);

        var room1 = Room(4100, 0, 8);
        var room2 = Room(4101, 1, 8);
        var room3 = Room(4102, 2, 8);
        var room4 = Room(4103, 3, 8);
        var room5 = Room(4104, 3, 9);
        var room6 = Room(4105, 2, 9);
        var room7 = Room(4106, 1, 9);

        room1.Connect(new(28, 15), room2, new(1, 14), locked: false);
        room2.Connect(new(28, 15), room3, new(1, 14), locked: false, backLocked: true);
        var (room3ToRoom4, _) = room3.Connect(new(28, 14), room4, new(1, 15));
        var (room4ToRoom5, _) = room4.Connect(new(14, 28), room5, new(14, 1), backLocked: false);
        room5.Connect(new(1, 15), room6, new(28, 15), locked: false, backLocked: true);
        var (room6ToRoom7, _) = room6.Connect(new(1, 14), room7, new(28, 15), backLocked: false);
        var room7Exit = room7.Exit(new(1, 15));

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.OnEnter(r => r.Dialog(6000));

        room3.Spawn(Npc(320).At(11, 15));
        room3.OnEnter(r => r.Dialog(6001))
            .OnDialogClosed(6001, r => r
                .Spawn(
                    Monster(30).At(9, 14).OnDeath(r => r
                        .Spawn(
                            Monster(30).At(19, 15).OnDeath(r => r
                                .Spawn(Monster(26).At(20, 20).OnDeath(r => r.Spawn(Monster(31).At(16, 9))))))))
                .Objective(LanguageKey.TIMESPACE_GOAL_WATCH_OUT_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(room3ToRoom4)
                .Say(LanguageKey.TIMESPACE_ALL_MONSTERS_DEFEATED));

        room4.Spawn(Npc(320).At(7, 16));
        room4.OnEnter(r => r.Dialog(6002))
            .OnDialogClosed(6002, r => r
                .Spawn(
                    Monster(26).At(12, 11).OnDeath(r => r
                        .Spawn(Monster(31).At(16, 7).OnDeath(r => r.Spawn(Monster(31).At(9, 14))))))
                .Objective(LanguageKey.TIMESPACE_GOAL_MONSTERS_KILL_THEM_ALL))
            .OnCleared(r => r
                .OpenDoor(room4ToRoom5)
                .AddTime(TimeSpan.FromSeconds(100))
                .Say(LanguageKey.TIMESPACE_ALL_MONSTERS_DEFEATED));

        room5.OnEnter(r => r.Say(LanguageKey.TIMESPACE_EXIT_IS_NEAR));

        room6.Spawn(Monster(31).At(19, 14).OnDeath(r => r.Spawn(Monster(26).At(18, 21), Monster(26).At(20, 8))));
        room6.OnEnter(r => r
                .Objective(LanguageKey.TIMESPACE_GOAL_ENEMIES_APPROACHING_KILL_ALL))
            .OnCleared(r => r
                .OpenDoor(room6ToRoom7)
                .AddTime(TimeSpan.FromSeconds(80))
                .Dialog(6003));

        room7.Lever(new(15, 15)).OnUse(r => r.OpenDoor(room7Exit));
        room7.OnEnter(r => r.Dialog(6004))
            .OnDialogClosed(6004, r => r
                .Spawn(
                    Monster(26).At(14, 21).OnDeath(r => r
                        .Spawn(Monster(31).At(16, 6).OnDeath(r => r.Spawn(Monster(26).At(13, 8)))))));
    }
}

return new TimeSpace1();
