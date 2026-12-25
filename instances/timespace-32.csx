public class TimeSpace32 : TimeSpaceScript
{
    public TimeSpace32() : base(32, LanguageKey.TIMESPACE_32_TITLE)
    {
        Levels(42, 99);
        Start(11, 11);
        Requires(1012, 4);
        Lives(3);
        Clock(TimeSpan.FromSeconds(850));
        Draw(704, 1);
        Draw(1028, 2);
        Special(1013, 20);
        Reward(2028, 5);
        Reward(1087, 1);
        Reputation(420);

        var room1 = Room(4202, 2, 9);
        var room2 = Room(4200, 3, 9);
        var room3 = Room(2100, 4, 9);
        var room4 = Room(2101, 4, 8);
        var room5 = Room(2101, 3, 8);

        room1.Connect(new(28, 15), room2, new(1, 15), locked: false);
        room2.Connect(new(28, 15), room3, new(9, 36), locked: false);
        room2.Connect(new(14, 1), room5, new(20, 35));
        var room2Exit = room2.Exit(new(14, 28));
        var (_, room4ToRoom3) = room3.Connect(new(34, 11), room4, new(20, 35), locked: false, backLocked: true);
        var (room4ToRoom5, _) = room4.Connect(new(5, 20), room5, new(35, 20), backLocked: false);

        room1.OnEnter(r => r
                .SayToRoom(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.OnEnter(r => r
                .SayToRoom(LanguageKey.TIMESPACE_HUNT_UNTIL_BOTTOM_EXIT_OPENS));

        room3.OnEnter(r => r
                .StartRoomClock(TimeSpan.FromSeconds(300))
                .Objective(LanguageKey.TIMESPACE_GOAL_GO_HUNTING_FIVE_MINUTES)
                .SayToRoom(Game18NConstString.EnemiesReinforcements)
                .Spawn(
                    Monster(82).Anywhere().Count(2),
                    Monster(103).Anywhere().Count(2),
                    Monster(138).Anywhere().Count(3))
                .After(TimeSpan.FromSeconds(30), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(82).Anywhere().Count(2),
                        Monster(103).Anywhere().Count(2),
                        Monster(138).Anywhere().Count(3)))
                .After(TimeSpan.FromSeconds(60), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(82).Anywhere().Count(2),
                        Monster(103).Anywhere().Count(2),
                        Monster(138).Anywhere().Count(3)))
                .After(TimeSpan.FromSeconds(90), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(82).Anywhere().Count(2),
                        Monster(103).Anywhere().Count(2),
                        Monster(138).Anywhere().Count(3)))
                .After(TimeSpan.FromSeconds(120), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(82).Anywhere().Count(2),
                        Monster(103).Anywhere().Count(2),
                        Monster(138).Anywhere().Count(3),
                        Monster(377).Anywhere().Count(2)))
                .After(TimeSpan.FromSeconds(150), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(Monster(82).Anywhere().Count(2), Monster(103).Anywhere().Count(2)))
                .After(TimeSpan.FromSeconds(180), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(82).Anywhere().Count(2),
                        Monster(103).Anywhere().Count(2),
                        Monster(377).Anywhere().Count(3))))
            .OnClockOut(r => r.SayToRoom(LanguageKey.TIMESPACE_HUNTING_TIME_OVER));

        room4.Lever(new(20, 18));
        room4.OnEnter(r => r
                .StartRoomClock(TimeSpan.FromSeconds(200))
                .Objective(LanguageKey.TIMESPACE_GOAL_GO_HUNTING_THREE_MINUTES)
                .SayToRoom(Game18NConstString.EnemiesReinforcements)
                .Spawn(Monster(73).Anywhere().Count(2), Monster(377).Anywhere().Count(5))
                .After(TimeSpan.FromSeconds(30), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(Monster(73).Anywhere().Count(2)))
                .After(TimeSpan.FromSeconds(60), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(Monster(73).Anywhere().Count(2), Monster(377).Anywhere().Count(2)))
                .After(TimeSpan.FromSeconds(90), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(Monster(73).Anywhere().Count(2)))
                .After(TimeSpan.FromSeconds(120), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(73).Anywhere().Count(2),
                        Monster(138).Anywhere().Count(5),
                        Monster(377).Anywhere().Count(3)))
                .After(TimeSpan.FromSeconds(150), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(Monster(73).Anywhere().Count(2), Monster(138).Anywhere().Count(5)))
                .After(TimeSpan.FromSeconds(180), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(Monster(73).Anywhere().Count(2), Monster(138).Anywhere().Count(5))))
            .OnClockOut(r => r
                .Dismiss(73, 138, 377)
                .Unlock(room4ToRoom3, room4ToRoom5)
                .SayToRoom(LanguageKey.TIMESPACE_MONSTERS_VANISH_EXIT_OPENS));

        room5.Lever(new(20, 19));
        room5.OnEnter(r => r
                .StartRoomClock(TimeSpan.FromSeconds(300))
                .Objective(LanguageKey.TIMESPACE_GOAL_HUNT_AS_MANY_FIVE_MINUTES)
                .SayToRoom(Game18NConstString.EnemiesReinforcements)
                .Spawn(
                    Monster(60).Anywhere().Count(2),
                    Monster(103).Anywhere().Count(2),
                    Monster(138).Anywhere().Count(3))
                .After(TimeSpan.FromSeconds(30), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(60).Anywhere().Count(2),
                        Monster(103).Anywhere().Count(2),
                        Monster(138).Anywhere().Count(3)))
                .After(TimeSpan.FromSeconds(60), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(60).Anywhere().Count(2),
                        Monster(103).Anywhere().Count(2),
                        Monster(138).Anywhere().Count(3)))
                .After(TimeSpan.FromSeconds(90), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(60).Anywhere().Count(2),
                        Monster(103).Anywhere().Count(2),
                        Monster(138).Anywhere().Count(3)))
                .After(TimeSpan.FromSeconds(120), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(60).Anywhere().Count(2),
                        Monster(103).Anywhere().Count(2),
                        Monster(138).Anywhere().Count(3),
                        Monster(377).Anywhere().Count(2)))
                .After(TimeSpan.FromSeconds(150), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(Monster(60).Anywhere().Count(2), Monster(103).Anywhere().Count(2)))
                .After(TimeSpan.FromSeconds(180), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(60).Anywhere().Count(2),
                        Monster(103).Anywhere().Count(2),
                        Monster(377).Anywhere().Count(3))))
            .OnClockOut(r => r
                .SayToRoom(LanguageKey.TIMESPACE_HUNTING_TIME_OVER)
                // One complete run only: the hub exit was open when the player came back after this clock ended.
                .Unlock(room2Exit));
    }
}

return new TimeSpace32();
