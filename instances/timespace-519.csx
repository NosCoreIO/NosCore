public class TimeSpace519 : TimeSpaceScript
{
    public TimeSpace519() : base(519, LanguageKey.TIMESPACE_519_TITLE)
    {
        Levels(35, 99);
        MonsterLevel(60, 39);
        MonsterLevel(82, 38);
        MonsterLevel(84, 40, maxHp: 2331);
        MonsterLevel(143, 38);
        Start(11, 11);
        Lives(1);
        GoldPerKill(91);
        Reputation(70);
        Objective(ObjectiveKind.KillMonster, 73, 1);

        var room1 = Room(4100, 3, 11);
        var room2 = Room(4101, 3, 10);
        var room3 = Room(4102, 3, 9);
        var room4 = Room(4103, 4, 9);
        var room5 = Room(4101, 4, 8);
        var room6 = Room(4102, 3, 8);
        var room7 = Room(4105, 2, 8);
        var room8 = Room(4103, 3, 7);
        var room9 = Room(4107, 3, 6);
        var room10 = Room(4111, 2, 6);
        var room11 = Room(4111, 4, 6);
        var room12 = Room(4106, 3, 5);
        var room13 = Room(4109, 2, 9);
        var room14 = Room(4107, 3, 4);

        room1.Connect(new(14, 1), room2, new(14, 28), locked: false);
        room2.Connect(new(14, 1), room3, new(14, 28), locked: false);
        room3.Connect(new(28, 14), room4, new(1, 15), locked: false);
        var (room3ToRoom13, room13ToRoom3) = room3.Connect(new(1, 14), room13, new(28, 15));
        room4.Connect(new(14, 1), room5, new(14, 28), locked: false);
        room5.Connect(new(1, 14), room6, new(28, 14), locked: false);
        var (_, room8ToRoom6) = room6.Connect(new(14, 1), room8, new(14, 28), locked: false, backLocked: true);
        var (_, room7ToRoom6) = room6.Connect(new(1, 14), room7, new(28, 15), locked: false, backLocked: true);
        var (room8ToRoom9, _) = room8.Connect(new(14, 1), room9, new(14, 28), backLocked: false);
        room9.Connect(new(14, 1), room12, new(14, 28), locked: false);
        var (_, room11ToRoom9) = room9.Connect(new(28, 15), room11, new(1, 15), locked: false, backLocked: true);
        var (_, room10ToRoom9) = room9.Connect(new(1, 14), room10, new(28, 15), locked: false, backLocked: true);
        var (room12ToRoom14, room14ToRoom12) = room12.Connect(new(14, 1), room14, new(14, 28));

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.OnEnter(r => r.StartClock(TimeSpan.FromSeconds(300)));

        room3.Spawn(
            Monster(65).At(17, 17),
            Monster(65).At(17, 12),
            Monster(59).At(12, 16),
            Monster(59).At(12, 15),
            Monster(65).At(8, 15),
            Monster(65).At(8, 10));

        room4.Spawn(
            Monster(59).At(21, 16),
            Monster(59).At(17, 13),
            Monster(137).At(15, 18),
            Monster(22).At(15, 13),
            Monster(137).At(14, 11),
            Monster(22).At(12, 15),
            Monster(59).At(4, 14));

        room5.Spawn(
            Monster(137).At(20, 13),
            Monster(22).At(19, 15),
            Monster(142).At(13, 11),
            Monster(142).At(14, 19),
            Monster(137).At(13, 17),
            Monster(137).At(13, 12),
            Monster(22).At(10, 15));

        room6.Spawn(
            Monster(67).At(24, 14),
            Monster(142).At(19, 11),
            Monster(142).At(18, 16),
            Monster(67).At(14, 21),
            Monster(142).At(15, 12),
            Monster(137).At(12, 16),
            Monster(137).At(11, 14),
            Monster(142).At(12, 12));

        room7.Spawn(
            Monster(138).At(19, 16).Level(37),
            Monster(138).At(16, 13).Level(37),
            Monster(84).At(15, 17),
            Monster(84).At(14, 12),
            Monster(84).At(13, 20),
            Monster(138).At(13, 16).Level(37),
            Monster(84).At(13, 10),
            Monster(139).At(9, 14));
        room7.ClearedAfter(1, 139);
        room7.OnCleared(r => r
                .Unlock(room7ToRoom6)
                .AddTime(TimeSpan.FromSeconds(120))
                .Say(Game18NConstString.QuickMissionComplete)
                .Unlock(room3ToRoom13));

        room8.Spawn(
            Monster(138).At(23, 18),
            Monster(67).At(21, 12),
            Monster(142).At(21, 21),
            Monster(138).At(15, 16),
            Monster(142).At(16, 8),
            Monster(142).At(14, 19),
            Monster(67).At(14, 12),
            Monster(142).At(13, 8),
            Monster(142).At(10, 9),
            Monster(138).At(9, 17));
        room8.OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(100)))
            .OnCleared(r => r
                .Unlock(room8ToRoom9, room8ToRoom6)
                .AddTime(TimeSpan.FromSeconds(60))
                .Say(Game18NConstString.QuickMissionComplete)
                .StopRoomClock());

        room9.Spawn(
            Monster(67).At(24, 15),
            Monster(138).At(19, 19),
            Monster(138).At(17, 14),
            Monster(67).At(14, 9),
            Monster(67).At(15, 22),
            Monster(138).At(14, 13),
            Monster(67).At(12, 14));

        room10.Spawn(
            Monster(84).At(19, 15),
            Monster(84).At(18, 11),
            Monster(84).At(17, 23),
            Monster(67).At(13, 11),
            Monster(67).At(12, 17),
            Monster(67).At(10, 14),
            Monster(144).At(9, 12));
        var lastRoomLever = room10.Lever(new(4, 23)).OnUse(r =>
        {
            r.Unlock(room10ToRoom9).Say(Game18NConstString.NewGoal);
            if (r.WasCleared(room11) && r.WasCleared(room13))
            {
                r.Unlock(room12ToRoom14);
                r.In(room12)
                    .Announce(Game18NConstString.QuickMissionComplete)
                    .Announce(Game18NConstString.NewGoal);
            }
        });

        room11.Spawn(
            Monster(143).At(16, 19),
            Monster(143).At(16, 10),
            Monster(143).At(13, 12),
            Monster(143).At(11, 20),
            Monster(143).At(11, 14),
            Monster(143).At(10, 10),
            Monster(144).At(20, 14));
        room11.ClearedAfter(1, 144);
        room11.OnCleared(r => r
                .Unlock(room11ToRoom9)
                .AddTime(TimeSpan.FromSeconds(60))
                .Say(Game18NConstString.QuickMissionComplete));

        room13.Spawn(
            Monster(137).At(19, 18),
            Monster(137).At(19, 14),
            Monster(137).At(19, 11),
            Monster(82).At(16, 22),
            Monster(82).At(16, 19),
            Monster(82).At(16, 11),
            Monster(82).At(16, 7),
            Monster(60).At(9, 13),
            Monster(60).At(9, 11));
        room13.OnCleared(r => r
                .Unlock(room13ToRoom3)
                .Say(Game18NConstString.QuickMissionComplete));

        // The last room opens once both side rooms are cleared and the lever is pulled, in any order.
        OnAllCleared([room11, room13], r =>
        {
            if (r.WasUsed(lastRoomLever))
            {
                r.Unlock(room12ToRoom14);
            }
        });

        room14.Spawn(
            Monster(139).At(22, 15),
            Monster(84).At(18, 15),
            Monster(84).At(15, 15),
            Monster(143).At(9, 15),
            Monster(143).At(6, 15),
            Monster(73).At(16, 10));
        room14.ClearedAfter(1, 73);
        room14.OnCleared(r => r
                .Unlock(room14ToRoom12)
                .Say(Game18NConstString.QuickMissionComplete)
                .Say(Game18NConstString.NewGoal)
                .Succeed());
    }
}

return new TimeSpace519();
