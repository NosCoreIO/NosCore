public class TimeSpace2 : TimeSpaceScript
{
    public TimeSpace2() : base(2, LanguageKey.TIMESPACE_2_TITLE)
    {
        Levels(8, 99);
        Start(11, 11);
        Lives(3);
        Clock(TimeSpan.FromSeconds(3600));
        Draw(14, 1);
        Draw(1002, 2);
        Special(1012, 10);
        Reward(1035, 1);
        Reputation(80);

        var room1 = Room(4100, 0, 8);
        var room2 = Room(4106, 1, 8);
        var room3 = Room(4100, 2, 8);
        var room4 = Room(4105, 3, 8);
        var room5 = Room(4105, 2, 9);
        var room6 = Room(4107, 3, 9);
        var room7 = Room(4107, 4, 9);
        var room8 = Room(4107, 3, 10);
        var room9 = Room(4107, 2, 10);

        room1.Connect(new(28, 15), room2, new(1, 15), locked: false);
        room2.Connect(new(28, 15), room3, new(1, 15), locked: false, backLocked: true);
        var (room3ToRoom4, room4ToRoom3) = room3.Connect(new(28, 15), room4, new(1, 14));
        var (room3ToRoom5, _) = room3.Connect(new(14, 28), room5, new(14, 1), backLocked: false);
        room5.Connect(new(28, 15), room6, new(1, 14), locked: false);
        var (_, room9ToRoom5) = room5.Connect(new(14, 28), room9, new(14, 1), locked: false, backLocked: true);
        room6.Connect(new(28, 15), room7, new(1, 14), locked: false);
        var (_, room8ToRoom6) = room6.Connect(new(14, 28), room8, new(14, 1), locked: false, backLocked: true);
        room7.Exit(new(28, 15), locked: false);

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.OnEnter(r => r.Dialog(6005));

        room3.Lever(new(14, 19)).OnUse(r => r
            .AddTime(TimeSpan.FromSeconds(1))
            .Objective(LanguageKey.TIMESPACE_GOAL_MUST_KILL_ALL_IN_TIME)
            .Spawn(Monster(31).At(11, 15), Monster(31).At(11, 12)));
        room3.OnEnter(r => r.Dialog(6006))
            .OnCleared(r => r
                .OpenDoor(room3ToRoom4, room3ToRoom5)
                .AddTime(TimeSpan.FromSeconds(60))
                .Dialog(6007));

        room4.Spawn(
            Monster(54).At(9, 15).OnDeath(r => r.Spawn(Monster(54).At(15, 9).Bonus())),
            Monster(54).At(8, 10));
        room4.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_IS_IT_A_DEAD_END))
            .OnCleared(r => r
                .OpenDoor(room4ToRoom3)
                .AddTime(TimeSpan.FromSeconds(80))
                .Dialog(6008));

        room7.OnEnter(r => r.Dialog(6011));

        room8.Spawn(
            Monster(54).At(11, 19).OnDeath(r => r.Spawn(Monster(9).At(10, 10))),
            Monster(54).At(8, 18).Bonus());
        room8.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_DEAD_END_HURRY))
            .OnCleared(r => r
                .OpenDoor(room8ToRoom6)
                .Say(Game18NConstString.QuickMissionComplete));

        room9.Spawn(
            Monster(54).At(10, 17).OnDeath(r => r
                .Spawn(Monster(32).At(14, 10).OnDeath(r => r.Spawn(Monster(54).At(11, 11), Monster(54).At(18, 12))))));
        room9.OnEnter(r => r
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_FOR_BONUS_TIME))
            .OnCleared(r => r
                .OpenDoor(room9ToRoom5)
                .AddTime(TimeSpan.FromSeconds(30))
                .Say(LanguageKey.TIMESPACE_ALL_MONSTERS_DEFEATED));
    }
}

return new TimeSpace2();
