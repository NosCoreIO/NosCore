public class TimeSpace625 : TimeSpaceScript
{
    public TimeSpace625() : base(625, LanguageKey.TIMESPACE_625_TITLE)
    {
        Levels(30, 99);
        Start(11, 11);
        Lives(3);
        Clock(TimeSpan.FromSeconds(250));
        GoldPerKill(78);
        Reputation(900);

        var room1 = Room(4201, 4, 11);
        var room2 = Room(4206, 4, 10);
        var room3 = Room(4206, 4, 9);
        var room4 = Room(4206, 4, 8);

        var (_, room2ToRoom1) = room1.Connect(new(14, 1), room2, new(14, 28), locked: false, backLocked: true);
        var (room2ToRoom3, room3ToRoom2) = room2.Connect(new(14, 1), room3, new(14, 28));
        var (room3ToRoom4, room4ToRoom3) = room3.Connect(new(14, 1), room4, new(14, 28));
        var room4Exit = room4.Exit(new(14, 1));

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.Spawn(Monster(380).At(12, 18), Monster(380).At(7, 13));
        room2.OnKills(1, r => r.Spawn(Monster(380).At(18, 16)))
            .OnKills(2, r => r.Spawn(Monster(380).At(21, 14)))
            .OnKills(3, r => r.Spawn(Monster(380).At(11, 10)))
            .OnKills(4, r => r.Spawn(Monster(380).At(17, 10)));
        room2.OnEnter(r => r
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)
                .StartRoomClock(TimeSpan.FromSeconds(150)))
            .OnCleared(r => r
                .Unlock(room2ToRoom3, room2ToRoom1)
                .AddTime(TimeSpan.FromSeconds(30))
                .Say(Game18NConstString.QuickMissionComplete)
                .StopRoomClock());

        room3.Spawn(Monster(380).At(18, 16), Monster(380).At(11, 15));
        room3.OnKills(2, r => r.Spawn(Monster(380).At(11, 13), Monster(380).At(18, 13)))
            .OnKills(3, r => r.Spawn(Monster(380).At(11, 11)))
            .OnKills(4, r => r.Spawn(Monster(380).At(18, 11)))
            .OnKills(5, r => r.Spawn(Monster(380).At(11, 9), Monster(380).At(18, 8)));
        room3.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES).StartRoomClock(TimeSpan.FromSeconds(120)))
            .OnCleared(r => r
                .Unlock(room3ToRoom4, room3ToRoom2)
                .AddTime(TimeSpan.FromSeconds(50))
                .Say(Game18NConstString.QuickMissionComplete)
                .StopRoomClock());

        room4.Spawn(Monster(380).At(18, 17), Monster(380).At(11, 17));
        room4.OnKills(2, r => r.Spawn(Monster(380).At(12, 13), Monster(380).At(18, 13)))
            .OnKills(3, r => r.Spawn(Monster(380).At(15, 9)))
            .OnKills(4, r => r.Spawn(Monster(380).At(14, 19)))
            .OnKills(5, r => r.Spawn(Monster(380).At(15, 20)))
            .OnKills(7, r => r.Spawn(Monster(380).At(9, 15), Monster(380).At(21, 15)));
        room4.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES).StartRoomClock(TimeSpan.FromSeconds(90)))
            .OnCleared(r => r
                .Unlock(room4Exit)
                .Unlock(room4ToRoom3)
                .AddTime(TimeSpan.FromSeconds(60))
                .Say(Game18NConstString.QuickMissionComplete)
                .StopRoomClock());
    }
}

return new TimeSpace625();
