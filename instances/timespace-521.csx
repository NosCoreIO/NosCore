public class TimeSpace521 : TimeSpaceScript
{
    public TimeSpace521() : base(521, LanguageKey.TIMESPACE_521_TITLE)
    {
        Levels(45, 99);
        MonsterLevel(60, 40);
        MonsterLevel(62, 44);
        MonsterLevel(73, 42, maxHp: 2835);
        MonsterLevel(281, 50, maxHp: 5838);
        Start(11, 11);
        Lives(1);
        GoldPerKill(126);
        Reputation(90);
        Objective(ObjectiveKind.KillMonster, 281, 1);

        var room1 = Room(4100, 3, 11);
        var room2 = Room(4101, 3, 10);
        var room3 = Room(4102, 4, 10);
        var room4 = Room(4101, 4, 9);
        var room5 = Room(4104, 4, 8);
        var room6 = Room(4105, 3, 8);
        var room7 = Room(4106, 4, 7);
        var room8 = Room(4107, 3, 7);
        var room9 = Room(4106, 3, 6);
        var room10 = Room(4111, 3, 5);
        var room11 = Room(4110, 4, 5);
        var room12 = Room(4112, 3, 4);
        var room13 = Room(4111, 4, 4);
        var room14 = Room(4112, 4, 3);

        room1.Connect(new(14, 1), room2, new(14, 28), locked: false);
        room2.Connect(new(28, 15), room3, new(1, 14), locked: false);
        room3.Connect(new(14, 1), room4, new(14, 28), locked: false, backLocked: true);
        var (room4ToRoom5, _) = room4.Connect(new(14, 1), room5, new(14, 28), backLocked: false);
        room5.Connect(new(14, 1), room7, new(14, 28), locked: false);
        var (_, room6ToRoom5) = room5.Connect(new(1, 15), room6, new(28, 15), locked: false, backLocked: true);
        room7.Connect(new(1, 15), room8, new(28, 15), locked: false);
        var (room8ToRoom9, _) = room8.Connect(new(14, 1), room9, new(14, 28));
        var (room9ToRoom10, _) = room9.Connect(new(14, 1), room10, new(14, 28), backLocked: false);
        room10.Connect(new(14, 1), room12, new(14, 28), locked: false);
        var (_, room11ToRoom10) = room10.Connect(new(28, 15), room11, new(1, 15), locked: false, backLocked: true);
        room12.Connect(new(28, 14), room13, new(1, 15), locked: false, backLocked: true);
        var (room13ToRoom14, _) = room13.Connect(new(14, 1), room14, new(14, 28));

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.OnEnter(r => r.StartClock(TimeSpan.FromSeconds(450)));

        room3.Spawn(
            Monster(59).At(21, 15),
            Monster(59).At(17, 11),
            Monster(59).At(16, 8),
            Monster(59).At(14, 5),
            Monster(59).At(12, 9),
            Monster(59).At(4, 17));

        room4.Spawn(
            Monster(142).At(21, 20),
            Monster(59).At(20, 14),
            Monster(142).At(20, 9),
            Monster(142).At(18, 16),
            Monster(67).At(16, 12),
            Monster(59).At(14, 20),
            Monster(59).At(14, 9),
            Monster(67).At(11, 16),
            Monster(59).At(10, 14),
            Monster(67).At(10, 13));
        room4.OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(100)))
            .OnCleared(r => r
                .Unlock(room4ToRoom5)
                .Say(Game18NConstString.QuickMissionComplete)
                .StopRoomClock());

        room5.Spawn(
            Monster(67).At(24, 14),
            Monster(67).At(19, 13),
            Monster(67).At(12, 11),
            Monster(84).At(16, 8),
            Monster(84).At(12, 18),
            Monster(67).At(8, 14));

        room6.Spawn(
            Monster(60).At(21, 11),
            Monster(60).At(20, 19),
            Monster(138).At(17, 15).Level(37),
            Monster(138).At(14, 14).Level(37),
            Monster(138).At(13, 17).Level(37),
            Monster(60).At(13, 10),
            Monster(60).At(10, 17));
        room6.OnCleared(r => r
                .Unlock(room6ToRoom5)
                .Say(Game18NConstString.QuickMissionComplete));

        room7.Spawn(
            Monster(85).At(20, 17),
            Monster(132).At(14, 15),
            Monster(85).At(12, 15),
            Monster(85).At(6, 17));

        room8.Spawn(
            Monster(141).At(22, 15),
            Monster(141).At(19, 17),
            Monster(141).At(19, 11),
            Monster(141).At(16, 13),
            Monster(141).At(15, 18),
            Monster(141).At(13, 14),
            Monster(141).At(10, 11),
            Monster(141).At(11, 17));
        room8.Lever(new(23, 15)).OnUse(r => r.Unlock(room8ToRoom9).Say(Game18NConstString.NewGoal));

        room9.Spawn(
            Monster(62).At(20, 19),
            Monster(62).At(15, 13),
            Monster(62).At(14, 17));
        room9.OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(100)))
            .OnCleared(r => r
                .Unlock(room9ToRoom10)
                .Say(Game18NConstString.QuickMissionComplete)
                .StopRoomClock());

        room10.Spawn(
            Monster(142).At(23, 15),
            Monster(142).At(19, 12),
            Monster(142).At(17, 17),
            Monster(138).At(14, 10),
            Monster(138).At(12, 19),
            Monster(138).At(11, 9),
            Monster(142).At(9, 15));

        room11.Spawn(
            Monster(138).At(21, 14),
            Monster(22).At(16, 18),
            Monster(22).At(16, 12),
            Monster(138).At(15, 15),
            Monster(22).At(14, 18),
            Monster(22).At(14, 12),
            Monster(138).At(6, 15));
        room11.OnCleared(r => r
                .Unlock(room11ToRoom10)
                .Say(Game18NConstString.QuickMissionComplete));

        room13.Spawn(
            Monster(73).At(21, 14),
            Monster(85).At(19, 17).Level(42, maxHp: 2835),
            Monster(73).At(14, 19),
            Monster(132).At(14, 10).Level(47),
            Monster(85).At(12, 19).Level(42, maxHp: 2835),
            Monster(73).At(4, 14));
        room13.OnCleared(r => r
                .Unlock(room13ToRoom14)
                .AddTime(TimeSpan.FromSeconds(600))
                .Say(Game18NConstString.QuickMissionComplete));

        room14.Spawn(
            Monster(142).At(24, 12),
            Monster(142).At(19, 15),
            Monster(67).At(19, 10),
            Monster(137).At(9, 15),
            Monster(67).At(10, 11),
            Monster(137).At(5, 12),
            Monster(281).At(14, 9));
        room14.ClearedAfter(1, 281);
        room14.OnCleared(r => r
                .Say(Game18NConstString.QuickMissionComplete)
                .Say(Game18NConstString.NewGoal)
                .Dialog(6331))
            .OnDialogClosed(6331, r => r
                .Say(Game18NConstString.NewGoal)
                .Succeed());
    }
}

return new TimeSpace521();
