public class TimeSpace520 : TimeSpaceScript
{
    public TimeSpace520() : base(520, LanguageKey.TIMESPACE_520_TITLE)
    {
        Levels(45, 99);
        MonsterLevel(60, 39);
        MonsterLevel(61, 43);
        MonsterLevel(62, 45);
        MonsterLevel(69, 44);
        MonsterLevel(84, 40, maxHp: 2331);
        MonsterLevel(139, 41);
        MonsterLevel(144, 42);
        Start(11, 11);
        Lives(1);
        GoldPerKill(126);
        Reputation(90);
        Objective(ObjectiveKind.KillMonster, 74, 1);
        Objective(ObjectiveKind.UseObject, 1048, 3);

        var room1 = Room(4100, 3, 11);
        var room2 = Room(4101, 3, 10);
        var room3 = Room(4102, 2, 10);
        var room4 = Room(4104, 1, 10);
        var room5 = Room(4103, 4, 10);
        var room6 = Room(4108, 5, 10);
        var room7 = Room(4106, 3, 9);
        var room8 = Room(4105, 2, 9);
        var room9 = Room(4107, 4, 9);
        var room10 = Room(4101, 3, 8);
        var room11 = Room(4102, 3, 7);
        var room12 = Room(4112, 2, 7);
        var room13 = Room(4113, 2, 6);
        var room14 = Room(4105, 2, 5);
        var room15 = Room(4111, 4, 7);
        var room16 = Room(4112, 4, 6);
        var room17 = Room(4112, 4, 5);
        var room18 = Room(4101, 3, 6);

        room1.Connect(new(14, 1), room2, new(14, 28), locked: false);
        room2.Connect(new(14, 1), room7, new(14, 28), locked: false);
        room2.Connect(new(28, 15), room5, new(1, 15), locked: false);
        room2.Connect(new(1, 14), room3, new(28, 14), locked: false);
        var (room3ToRoom4, room4ToRoom3) = room3.Connect(new(1, 14), room4, new(28, 15));
        var (room5ToRoom6, room6ToRoom5) = room5.Connect(new(28, 15), room6, new(5, 15));
        room7.Connect(new(14, 1), room10, new(14, 28), locked: false);
        var (_, room9ToRoom7) = room7.Connect(new(28, 15), room9, new(1, 14), locked: false, backLocked: true);
        var (_, room8ToRoom7) = room7.Connect(new(1, 15), room8, new(28, 15), locked: false, backLocked: true);
        var (room10ToRoom11, _) = room10.Connect(new(14, 1), room11, new(14, 28), backLocked: false);
        var (room11ToRoom18, _) = room11.Connect(new(14, 1), room18, new(14, 28));
        room11.Connect(new(28, 14), room15, new(1, 15), locked: false);
        room11.Connect(new(1, 14), room12, new(28, 14), locked: false);
        var (_, room13ToRoom12) = room12.Connect(new(14, 1), room13, new(14, 28), locked: false, backLocked: true);
        var (_, room14ToRoom13) = room13.Connect(new(14, 1), room14, new(14, 28), locked: false, backLocked: true);
        room15.Connect(new(14, 1), room16, new(14, 28), locked: false);
        var (_, room17ToRoom16) = room16.Connect(new(14, 1), room17, new(14, 28), locked: false, backLocked: true);

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.OnEnter(r => r.StartClock(TimeSpan.FromSeconds(420)));

        room3.Spawn(
            Monster(59).At(19, 19),
            Monster(59).At(19, 12),
            Monster(59).At(18, 15),
            Monster(137).At(13, 10),
            Monster(137).At(12, 22),
            Monster(59).At(10, 17),
            Monster(59).At(6, 18));
        room3.Lever(new(14, 15)).OnUse(r => r.Unlock(room3ToRoom4).Say(Game18NConstString.NewGoal));

        room4.Spawn(
            Monster(59).At(17, 19),
            Monster(59).At(16, 13),
            Monster(59).At(16, 9),
            Monster(59).At(15, 19),
            Monster(141).At(12, 20),
            Monster(141).At(10, 14),
            Monster(141).At(12, 11),
            Monster(67).At(8, 18),
            Monster(67).At(8, 13));
        var northSculpture = room4.Sculpture(new(15, 15), 1048, 1049).OnUse(r =>
        {
            r.Say(Game18NConstString.ObjectHasBeenMoved)
                .Unlock(room4ToRoom3)
                .Say(Game18NConstString.NewGoal);

            // The way north also needs the survival room behind the east lever to have run out.
            if (r.IsOpen(room6ToRoom5))
            {
                r.Unlock(room10ToRoom11)
                    .In(room10)
                    .Announce(Game18NConstString.QuickMissionComplete)
                    .Announce(Game18NConstString.NewGoal);
            }
        });

        room5.Spawn(
            Monster(137).At(22, 14),
            Monster(137).At(20, 11),
            Monster(59).At(19, 18),
            Monster(59).At(16, 18),
            Monster(59).At(12, 15),
            Monster(137).At(11, 9),
            Monster(59).At(9, 17),
            Monster(137).At(7, 12));
        room5.Lever(new(16, 16)).OnUse(r => r.Unlock(room5ToRoom6).Say(Game18NConstString.NewGoal));

        room6.Spawn(
            Monster(23).At(17, 16),
            Monster(67).At(16, 17),
            Monster(67).At(16, 14),
            Monster(138).At(16, 8),
            Monster(138).At(15, 20),
            Monster(67).At(14, 17),
            Monster(23).At(13, 16),
            Monster(67).At(13, 14),
            Monster(59).At(8, 16),
            Monster(59).At(11, 11));
        room6.OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(120)))
            .OnClockOut(r =>
            {
                r.Dismiss(23, 59, 67, 138)
                    .Unlock(room6ToRoom5)
                    .Say(Game18NConstString.QuickMissionComplete)
                    .Say(Game18NConstString.NewGoal);
                if (r.WasUsed(northSculpture))
                {
                    r.Unlock(room10ToRoom11)
                        .In(room10)
                        .Announce(Game18NConstString.QuickMissionComplete)
                        .Announce(Game18NConstString.NewGoal);
                }
            });

        room7.Spawn(
            Monster(142).At(20, 13),
            Monster(142).At(20, 17),
            Monster(103).At(13, 16),
            Monster(142).At(15, 15),
            Monster(103).At(14, 12),
            Monster(142).At(11, 17),
            Monster(142).At(9, 12));

        room8.Spawn(
            Monster(141).At(17, 17),
            Monster(141).At(17, 11),
            Monster(143).At(16, 19).Level(38),
            Monster(143).At(15, 15),
            Monster(143).At(15, 9).Level(38),
            Monster(138).At(13, 11),
            Monster(138).At(12, 17),
            Monster(83).At(10, 14).Level(41, maxHp: 4836));
        room8.OnCleared(r => r
                .Unlock(room8ToRoom7)
                .AddTime(TimeSpan.FromSeconds(200))
                .Say(Game18NConstString.QuickMissionComplete));

        room9.Spawn(
            Monster(84).At(19, 13),
            Monster(84).At(20, 16),
            Monster(138).At(20, 18),
            Monster(138).At(18, 13),
            Monster(138).At(16, 10),
            Monster(138).At(15, 22),
            Monster(142).At(12, 22),
            Monster(142).At(12, 18),
            Monster(142).At(12, 14),
            Monster(142).At(12, 9));
        room9.Sculpture(new(15, 15), 1048, 1049).OnUse(r => r
            .Say(Game18NConstString.ObjectHasBeenMoved)
            .Unlock(room9ToRoom7)
            .Say(Game18NConstString.NewGoal));

        room12.Spawn(
            Monster(23).At(18, 17),
            Monster(23).At(18, 13),
            Monster(23).At(14, 18),
            Monster(23).At(13, 13));

        room13.OnCleared(r => r
                .Unlock(room13ToRoom12)
                .Say(Game18NConstString.QuickMissionComplete));

        room14.Spawn(
            Monster(61).At(23, 15),
            Monster(60).At(21, 12),
            Monster(60).At(17, 15),
            Monster(61).At(14, 15),
            Monster(60).At(10, 16),
            Monster(60).At(8, 12),
            Monster(61).At(5, 17),
            Monster(62).At(13, 12));
        room14.ClearedAfter(1, 62);
        room14.OnCleared(r => r
                .Unlock(room14ToRoom13)
                .AddTime(TimeSpan.FromSeconds(300))
                .Say(Game18NConstString.QuickMissionComplete)
                .In(room13)
                .Spawn(
                    Monster(61).At(20, 14),
                    Monster(61).At(19, 18),
                    Monster(69).At(17, 15),
                    Monster(69).At(16, 7),
                    Monster(61).At(12, 17),
                    Monster(69).At(10, 13)));

        room15.Spawn(Monster(83).At(16, 11), Monster(83).At(13, 20), Monster(83).At(7, 14));

        room16.Spawn(
            Monster(82).At(23, 13),
            Monster(144).At(18, 10),
            Monster(144).At(15, 15),
            Monster(82).At(15, 19),
            Monster(144).At(13, 14),
            Monster(82).At(10, 20),
            Monster(82).At(8, 15));

        room17.Spawn(
            Monster(67).At(21, 17),
            Monster(67).At(22, 11),
            Monster(143).At(18, 14),
            Monster(67).At(17, 21),
            Monster(67).At(16, 11),
            Monster(143).At(15, 18),
            Monster(143).At(12, 13),
            Monster(67).At(10, 16),
            Monster(67).At(6, 11));
        room17.Sculpture(new(15, 15), 1048, 1049).OnUse(r => r
            .Say(Game18NConstString.ObjectHasBeenMoved)
            .Unlock(room17ToRoom16)
            .Say(Game18NConstString.NewGoal)
            .Unlock(room11ToRoom18)
            .In(room11)
            .Announce(Game18NConstString.QuickMissionComplete)
            .Announce(Game18NConstString.NewGoal));

        room18.Spawn(
            Monster(61).At(21, 14),
            Monster(139).At(16, 16),
            Monster(61).At(14, 25),
            Monster(139).At(11, 16),
            Monster(61).At(6, 13),
            Monster(74).At(14, 9));
        room18.ClearedAfter(1, 74);
        room18.OnCleared(r => r
                .Say(Game18NConstString.QuickMissionComplete)
                .Say(Game18NConstString.NewGoal)
                .Succeed());
    }
}

return new TimeSpace520();
