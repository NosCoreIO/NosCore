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
                    Monster(82).At(25, 23),
                    Monster(82).At(19, 27),
                    Monster(103).At(54, 59),
                    Monster(103).At(19, 48),
                    Monster(138).At(46, 49),
                    Monster(138).At(40, 17),
                    Monster(138).At(58, 33))
                .After(TimeSpan.FromSeconds(30), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(82).At(33, 51),
                        Monster(82).At(23, 38),
                        Monster(103).At(46, 56),
                        Monster(103).At(42, 39),
                        Monster(138).At(38, 36),
                        Monster(138).At(49, 33),
                        Monster(138).At(32, 33)))
                .After(TimeSpan.FromSeconds(60), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(82).At(31, 22),
                        Monster(82).At(35, 46),
                        Monster(103).At(40, 15),
                        Monster(103).At(12, 18),
                        Monster(138).At(32, 37),
                        Monster(138).At(12, 26),
                        Monster(138).At(10, 38)))
                .After(TimeSpan.FromSeconds(90), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(82).At(36, 14),
                        Monster(82).At(21, 18),
                        Monster(103).At(58, 32),
                        Monster(103).At(11, 37),
                        Monster(138).At(36, 56),
                        Monster(138).At(46, 23),
                        Monster(138).At(23, 30)))
                .After(TimeSpan.FromSeconds(120), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(82).At(50, 48),
                        Monster(82).At(57, 23),
                        Monster(103).At(33, 45),
                        Monster(103).At(45, 15),
                        Monster(138).At(36, 47),
                        Monster(138).At(41, 57),
                        Monster(138).At(53, 23),
                        Monster(377).At(31, 56),
                        Monster(377).At(21, 43)))
                .After(TimeSpan.FromSeconds(150), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(82).At(28, 29),
                        Monster(82).At(40, 55),
                        Monster(103).At(40, 32),
                        Monster(103).At(19, 32)))
                .After(TimeSpan.FromSeconds(180), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(82).At(33, 50),
                        Monster(82).At(42, 39),
                        Monster(103).At(9, 59),
                        Monster(103).At(32, 38),
                        Monster(377).At(27, 43),
                        Monster(377).At(28, 33),
                        Monster(377).At(56, 45))))
            .OnClockOut(r => r.SayToRoom(LanguageKey.TIMESPACE_HUNTING_TIME_OVER));

        room4.Lever(new(20, 18));
        room4.OnEnter(r => r
                .StartRoomClock(TimeSpan.FromSeconds(200))
                .Objective(LanguageKey.TIMESPACE_GOAL_GO_HUNTING_THREE_MINUTES)
                .SayToRoom(Game18NConstString.EnemiesReinforcements)
                .Spawn(
                    Monster(73).At(21, 17),
                    Monster(73).At(15, 5),
                    Monster(377).At(11, 13),
                    Monster(377).At(34, 20),
                    Monster(377).At(18, 35),
                    Monster(377).At(18, 30),
                    Monster(377).At(33, 23))
                .After(TimeSpan.FromSeconds(30), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(Monster(73).At(26, 8), Monster(73).At(12, 8)))
                .After(TimeSpan.FromSeconds(60), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(73).At(13, 26),
                        Monster(73).At(22, 8),
                        Monster(377).At(24, 17),
                        Monster(377).At(13, 18)))
                .After(TimeSpan.FromSeconds(90), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(Monster(73).At(10, 9), Monster(73).At(28, 12)))
                .After(TimeSpan.FromSeconds(120), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(73).At(12, 21),
                        Monster(73).At(24, 14),
                        Monster(138).At(21, 16),
                        Monster(138).At(32, 24),
                        Monster(138).At(18, 21),
                        Monster(138).At(17, 17),
                        Monster(138).At(31, 18),
                        Monster(377).At(22, 26),
                        Monster(377).At(8, 25),
                        Monster(377).At(18, 9)))
                .After(TimeSpan.FromSeconds(150), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(73).At(28, 24),
                        Monster(73).At(29, 34),
                        Monster(138).At(23, 16),
                        Monster(138).At(29, 13),
                        Monster(138).At(29, 29),
                        Monster(138).At(17, 13),
                        Monster(138).At(15, 7)))
                .After(TimeSpan.FromSeconds(180), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(73).At(21, 27),
                        Monster(73).At(9, 24),
                        Monster(138).At(23, 10),
                        Monster(138).At(21, 15),
                        Monster(138).At(19, 12),
                        Monster(138).At(10, 13),
                        Monster(138).At(11, 9))))
            .OnClockOut(r => r
                .Dismiss(73, 138, 377)
                .Unlock(room4ToRoom3, room4ToRoom5)
                .SayToRoom(Game18NConstString.ADoorHasOpened)
                .SayToRoom(LanguageKey.TIMESPACE_MONSTERS_VANISH_EXIT_OPENS));

        room5.Lever(new(20, 19));
        room5.OnEnter(r => r
                .StartRoomClock(TimeSpan.FromSeconds(300))
                .Objective(LanguageKey.TIMESPACE_GOAL_HUNT_AS_MANY_FIVE_MINUTES)
                .SayToRoom(Game18NConstString.EnemiesReinforcements)
                .Spawn(
                    Monster(60).At(18, 15),
                    Monster(60).At(29, 23),
                    Monster(103).At(33, 16),
                    Monster(103).At(23, 22),
                    Monster(138).At(9, 15),
                    Monster(138).At(16, 14),
                    Monster(138).At(13, 10))
                .After(TimeSpan.FromSeconds(30), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(60).At(35, 23),
                        Monster(60).At(7, 15),
                        Monster(103).At(24, 20),
                        Monster(103).At(13, 18),
                        Monster(138).At(29, 9),
                        Monster(138).At(9, 30),
                        Monster(138).At(29, 12)))
                .After(TimeSpan.FromSeconds(60), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(60).At(21, 11),
                        Monster(60).At(33, 26),
                        Monster(103).At(22, 13),
                        Monster(103).At(13, 11),
                        Monster(138).At(21, 31),
                        Monster(138).At(26, 10),
                        Monster(138).At(35, 22)))
                .After(TimeSpan.FromSeconds(90), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(60).At(16, 25),
                        Monster(60).At(12, 21),
                        Monster(103).At(31, 11),
                        Monster(103).At(29, 31),
                        Monster(138).At(28, 21),
                        Monster(138).At(6, 15),
                        Monster(138).At(25, 22)))
                .After(TimeSpan.FromSeconds(120), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(60).At(16, 22),
                        Monster(60).At(15, 15),
                        Monster(103).At(29, 24),
                        Monster(103).At(29, 13),
                        Monster(138).At(19, 14),
                        Monster(138).At(31, 23),
                        Monster(138).At(34, 10),
                        Monster(377).At(28, 15),
                        Monster(377).At(17, 27)))
                .After(TimeSpan.FromSeconds(150), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(60).At(18, 14),
                        Monster(60).At(15, 31),
                        Monster(103).At(23, 30),
                        Monster(103).At(28, 19)))
                .After(TimeSpan.FromSeconds(180), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(60).At(11, 20),
                        Monster(60).At(31, 17),
                        Monster(103).At(25, 33),
                        Monster(103).At(21, 26),
                        Monster(377).At(13, 21),
                        Monster(377).At(27, 10),
                        Monster(377).At(14, 33))))
            .OnClockOut(r => r
                .SayToRoom(LanguageKey.TIMESPACE_HUNTING_TIME_OVER)
                // One complete run only: the hub exit was open when the player came back after this clock ended.
                .Unlock(room2Exit)
                .In(room2)
                .SayToRoom(Game18NConstString.ADoorHasOpened));
    }
}

return new TimeSpace32();
