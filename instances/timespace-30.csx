public class TimeSpace30 : TimeSpaceScript
{
    public TimeSpace30() : base(30, LanguageKey.TIMESPACE_30_TITLE)
    {
        Levels(40, 99);
        Start(11, 11);
        Requires(1012, 4);
        Lives(1);
        ProtectNpc();
        Clock(TimeSpan.FromSeconds(240));
        Objective(ObjectiveKind.Conversation, 6138, 1);
        Draw(74, 1);
        Draw(82, 1);
        Draw(90, 1);
        Special(217, 1);
        Reward(2133, 1);
        Reward(1087, 1);
        Reputation(400);

        var room1 = Room(4100, 0, 7);
        var room2 = Room(4100, 0, 8);
        var room3 = Room(4101, 1, 8);
        var room4 = Room(4104, 2, 8);
        var room5 = Room(4107, 3, 8);
        var room6 = Room(4111, 4, 8);
        var room7 = Room(4102, 1, 7);
        var room8 = Room(4102, 1, 6);
        var room9 = Room(4104, 2, 7);
        var room10 = Room(4106, 3, 7);
        var room11 = Room(4110, 4, 7);
        var room12 = Room(4103, 2, 6);
        var room13 = Room(4106, 3, 6);
        var room14 = Room(4109, 4, 6);
        var room15 = Room(4108, 3, 9);
        var room16 = Room(4105, 2, 9);
        var room17 = Room(4103, 1, 9);

        room1.Connect(new(14, 28), room2, new(14, 1), locked: false);
        room2.Connect(new(28, 15), room3, new(1, 14), locked: false);
        room3.Connect(new(14, 1), room7, new(14, 28), locked: false);
        room3.Connect(new(28, 15), room4, new(1, 15), locked: false);
        room4.Connect(new(28, 15), room5, new(1, 14), locked: false);
        var (_, room6ToRoom5) = room5.Connect(new(28, 15), room6, new(1, 15), locked: false, backLocked: true);
        var (room5ToRoom15, _) = room5.Connect(new(14, 28), room15, new(14, 5), backLocked: false);
        var room6Exit = room6.Exit(new(28, 15));
        room7.Connect(new(14, 1), room8, new(14, 28), locked: false);
        room7.Connect(new(28, 14), room9, new(1, 15), locked: false);
        room8.Connect(new(28, 14), room12, new(1, 15), locked: false);
        room9.Connect(new(28, 15), room10, new(1, 15), locked: false);
        var (_, room11ToRoom10) = room10.Connect(new(28, 15), room11, new(1, 15), locked: false, backLocked: true);
        room12.Connect(new(28, 15), room13, new(1, 15), locked: false);
        var (_, room14ToRoom13) = room13.Connect(new(28, 15), room14, new(1, 15), locked: false, backLocked: true);
        room15.Connect(new(5, 15), room16, new(28, 15), locked: false);
        room16.Connect(new(1, 14), room17, new(28, 15), locked: false);

        room1.OnEnter(r => r
                .SayToRoom(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.OnEnter(r => r.SayToRoom(Game18NConstString.NewGoal).Dialog(6137));

        room3.Spawn(
            Monster(67).At(20, 14),
            Monster(67).At(17, 17).Bonus(),
            Monster(67).At(15, 12).Bonus(),
            Monster(67).At(6, 15));
        room3.OnKills(1, r => r.Spawn(Monster(67).At(9, 11)))
            .OnKills(2, r => r.Spawn(Monster(67).At(11, 22)))
            .OnKills(3, r => r.Spawn(Monster(67).At(20, 10)));

        room4.Spawn(
            Monster(138).At(20, 10),
            Monster(67).At(15, 14),
            Monster(138).At(12, 11));
        room4.OnKills(1, r => r.Spawn(Monster(138).At(22, 14).Bonus()))
            .OnKills(2, r => r.Spawn(Monster(138).At(5, 17)))
            .OnKills(3, r => r.Spawn(Monster(67).At(12, 15)))
            .OnKills(4, r => r.Spawn(Monster(138).At(15, 20), Monster(138).At(19, 16)));

        room5.Spawn(
            Monster(17).At(25, 12),
            Monster(17).At(21, 17),
            Monster(17).At(19, 12).Bonus(),
            Monster(17).At(18, 22),
            Monster(17).At(14, 12),
            Monster(82).At(13, 17),
            Monster(82).At(12, 14));

        room6.Spawn(
            Monster(67).At(16, 21),
            Monster(67).At(14, 18),
            Monster(67).At(14, 11).Bonus(),
            Monster(67).At(10, 14));
        room6.OnKills(1, r => r.Spawn(Monster(82).At(17, 23)))
            .OnKills(2, r => r.Spawn(Monster(82).At(18, 18).Bonus(), Monster(82).At(18, 21)))
            .OnKills(4, r => r.Spawn(Monster(82).At(18, 15)))
            .OnKills(5, r => r.Spawn(Monster(82).At(17, 9), Monster(82).At(18, 11)));
        room6.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(room6ToRoom5)
                .Unlock(room6Exit)
                .AddTime(TimeSpan.FromSeconds(120))
                .SayToRoom(Game18NConstString.ADoorHasOpened)
                .SayToRoom(Game18NConstString.QuickMissionComplete));

        room7.Spawn(
            Monster(138).At(24, 17).Bonus(),
            Monster(82).At(13, 10).Bonus(),
            Monster(82).At(13, 4),
            Monster(138).At(13, 9).Bonus());
        room7.OnKills(2, r => r.Spawn(Monster(138).At(12, 10)))
            .OnKills(3, r => r.Spawn(Monster(82).At(17, 16)));

        room8.Spawn(
            Monster(17).At(23, 16).Bonus(),
            Monster(17).At(25, 12),
            Monster(17).At(7, 16));
        room8.OnKills(1, r => r.Spawn(Monster(67).At(20, 17)))
            .OnKills(2, r => r.Spawn(Monster(67).At(12, 18), Monster(67).At(16, 17)))
            .OnKills(4, r => r.Spawn(Monster(138).At(18, 12)))
            .OnKills(5, r => r.Spawn(Monster(138).At(13, 10)))
            .OnKills(6, r => r.Spawn(Monster(138).At(8, 12).Bonus()));

        room9.Spawn(
            Monster(67).At(16, 21),
            Monster(67).At(14, 18).Bonus(),
            Monster(67).At(7, 15));
        room9.OnKills(1, r => r.Spawn(Monster(60).At(21, 17)))
            .OnKills(2, r => r.Spawn(Monster(60).At(21, 12)))
            .OnKills(3, r => r.Spawn(Monster(60).At(10, 12).Bonus()));

        room10.Spawn(
            Monster(17).At(25, 16),
            Monster(17).At(20, 14),
            Monster(137).At(17, 19),
            Monster(137).At(17, 7),
            Monster(17).At(15, 17).Bonus(),
            Monster(17).At(23, 22),
            Monster(137).At(14, 9),
            Monster(137).At(13, 21));

        room11.Spawn(
            Monster(67).At(19, 14),
            Monster(67).At(18, 8),
            Monster(23).At(16, 12),
            Monster(23).At(15, 16).Bonus(),
            Monster(67).At(15, 5),
            Monster(23).At(13, 9),
            Monster(23).At(12, 18),
            Monster(23).At(9, 21),
            Monster(23).At(9, 7).Bonus(),
            Monster(23).At(6, 23),
            Monster(23).At(23, 10));
        room11.OnKills(1, r => r.Spawn(Monster(67).At(16, 23), Monster(67).At(18, 20)))
            .OnKills(3, r => r.Spawn(Monster(143).At(12, 12)))
            .OnKills(4, r => r.Spawn(Monster(143).At(11, 14)))
            .OnKills(5, r => r.Spawn(Monster(60).At(23, 13)))
            .OnKills(6, r => r.Spawn(Monster(60).At(23, 16)));
        room11.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(room11ToRoom10)
                .AddTime(TimeSpan.FromSeconds(200))
                .SayToRoom(Game18NConstString.ADoorHasOpened)
                .SayToRoom(Game18NConstString.QuickMissionComplete));

        room12.Spawn(
            Monster(82).At(22, 14),
            Monster(60).At(19, 10),
            Monster(60).At(15, 8),
            Monster(82).At(16, 18),
            Monster(82).At(11, 12).Bonus());

        room13.Spawn(
            Monster(142).At(15, 17).Bonus(),
            Monster(142).At(14, 20),
            Monster(142).At(14, 12),
            Monster(142).At(13, 10));
        room13.OnKills(3, r => r.Spawn(Monster(67).At(9, 12), Monster(67).At(9, 15), Monster(67).At(9, 19)))
            .OnKills(5, r => r.Spawn(Monster(60).At(16, 22).Bonus()))
            .OnKills(6, r => r.Spawn(Monster(60).At(22, 17)))
            .OnKills(7, r => r.Spawn(Monster(60).At(22, 12)))
            .OnKills(8, r => r.Spawn(Monster(60).At(19, 8)));

        room14.KeyAt(new(15, 15), 1057).OnUse(r => r
            .Unlock(room14ToRoom13)
            .AddTime(TimeSpan.FromSeconds(200))
            .SayToRoom(Game18NConstString.DoorOpenedSomewhere)
            .SayToRoom(Game18NConstString.ADoorHasOpened)
            .SayToRoom(Game18NConstString.FindKey)
            .SayToRoom(Game18NConstString.NewGoal)
            .Unlock(room5ToRoom15));

        room15.Spawn(
            Monster(67).At(18, 10),
            Monster(67).At(17, 17),
            Monster(67).At(15, 8),
            Monster(67).At(13, 11),
            Monster(67).At(12, 19));

        room16.Spawn(
            Monster(23).At(15, 22),
            Monster(23).At(15, 18).Bonus(),
            Monster(23).At(15, 13).Bonus(),
            Monster(23).At(15, 9),
            Monster(67).At(8, 17),
            Monster(67).At(9, 12));

        room17.Spawn(Npc(122).At(15, 17));
        room17.OnEnter(r => r.SayToRoom(Game18NConstString.NewGoal).Dialog(6138));
    }
}

return new TimeSpace30();
