public class TimeSpace47 : TimeSpaceScript
{
    public TimeSpace47() : base(47, LanguageKey.TIMESPACE_47_TITLE)
    {
        Levels(56, 99);
        Start(8, 12);
        Requires(1012, 5);
        Lives(1);
        Clock(TimeSpan.FromSeconds(360));
        Objective(ObjectiveKind.CollectItem, 1059, 1);
        Draw(707, 1);
        Special(1032, 8);
        Reward(2131, 4);
        Reward(1087, 1);
        Reputation(560);

        var room1 = Room(4814, 0, 6);
        var room2 = Room(4800, 1, 6);
        var room3 = Room(4812, 1, 5);
        var room4 = Room(4801, 2, 5);
        var room5 = Room(4800, 2, 6);
        var room6 = Room(4800, 3, 6);
        var room7 = Room(4801, 3, 5);
        var room8 = Room(4801, 4, 5);
        var room9 = Room(4800, 4, 6);
        var room10 = Room(4804, 5, 6);
        var room11 = Room(4809, 5, 5);
        var room12 = Room(4804, 5, 7);
        var room13 = Room(4800, 4, 7);
        var room14 = Room(4800, 3, 7);
        var room15 = Room(4800, 2, 7);
        var room16 = Room(4800, 1, 7);
        var room17 = Room(4811, 1, 8);
        var room18 = Room(4803, 2, 8);
        var room19 = Room(4803, 3, 8);
        var room20 = Room(4803, 4, 8);
        var room21 = Room(4810, 5, 8);

        room1.Portal(new(29, 14), room2, new(1, 14), locked: false);

        room2.Portal(new(15, 1), room3, new(15, 28), locked: false);
        room2.Portal(new(28, 14), room5, new(1, 14), locked: false);
        room2.Portal(new(15, 28), room16, new(15, 1), locked: false);
        room2.Portal(new(1, 14), room1, new(29, 14), locked: false);

        room3.Portal(new(29, 14), room4, new(1, 14), locked: false);
        room3.Portal(new(15, 28), room2, new(15, 1), locked: false);

        var room4ToRoom7 = room4.Portal(new(29, 14), room7, new(1, 14));
        var room4ToRoom5 = room4.Portal(new(15, 28), room5, new(15, 1));
        var room4ToRoom3 = room4.Portal(new(1, 14), room3, new(29, 14));

        room5.Portal(new(15, 1), room4, new(15, 28), locked: false);
        room5.Portal(new(28, 14), room6, new(1, 14), locked: false);
        room5.Portal(new(15, 28), room15, new(15, 1), locked: false);
        room5.Portal(new(1, 14), room2, new(28, 14), locked: false);

        var room6ToRoom7 = room6.Portal(new(15, 1), room7, new(15, 28));
        var room6ToRoom9 = room6.Portal(new(28, 14), room9, new(1, 14));
        var room6ToRoom14 = room6.Portal(new(15, 28), room14, new(15, 1));
        var room6ToRoom5 = room6.Portal(new(1, 14), room5, new(28, 14));

        room7.Portal(new(29, 14), room8, new(1, 14), locked: false);
        room7.Portal(new(15, 28), room6, new(15, 1), locked: false);
        room7.Portal(new(1, 14), room4, new(29, 14), locked: false);

        var room8ToRoom11 = room8.Portal(new(29, 14), room11, new(1, 14));
        var room8ToRoom9 = room8.Portal(new(15, 28), room9, new(15, 1));
        var room8ToRoom7 = room8.Portal(new(1, 14), room7, new(29, 14));

        room9.Portal(new(15, 1), room8, new(15, 28), locked: false);
        room9.Portal(new(28, 14), room10, new(1, 14), locked: false);
        room9.Portal(new(15, 28), room13, new(15, 1), locked: false);
        room9.Portal(new(1, 14), room6, new(28, 14), locked: false);

        room10.Portal(new(15, 0), room11, new(15, 28), locked: false);
        room10.Portal(new(15, 28), room12, new(15, 0), locked: false);
        room10.Portal(new(1, 14), room9, new(28, 14), locked: false);

        var room11ToRoom10 = room11.Portal(new(15, 28), room10, new(15, 0));
        var room11ToRoom8 = room11.Portal(new(1, 14), room8, new(29, 14));

        var room12ToRoom10 = room12.Portal(new(15, 0), room10, new(15, 28));
        var room12ToRoom21 = room12.Portal(new(15, 28), room21, new(15, 0));
        var room12ToRoom13 = room12.Portal(new(1, 14), room13, new(28, 14));

        room13.Portal(new(15, 1), room9, new(15, 28), locked: false);
        room13.Portal(new(28, 14), room12, new(1, 14), locked: false);
        room13.Portal(new(15, 28), room20, new(15, 0), locked: false);
        room13.Portal(new(1, 14), room14, new(28, 14), locked: false);

        room14.Portal(new(15, 1), room6, new(15, 28));
        room14.Portal(new(28, 14), room13, new(1, 14));
        var room14ToRoom19 = room14.Portal(new(15, 28), room19, new(15, 0));
        var room14ToRoom15 = room14.Portal(new(1, 14), room15, new(28, 14));

        room15.Portal(new(15, 1), room5, new(15, 28), locked: false);
        room15.Portal(new(28, 14), room14, new(1, 14), locked: false);
        room15.Portal(new(15, 28), room18, new(15, 0), locked: false);
        room15.Portal(new(1, 14), room16, new(28, 14), locked: false);

        room16.Portal(new(15, 1), room2, new(15, 28), locked: false);
        room16.Portal(new(28, 14), room15, new(1, 14), locked: false);
        room16.Portal(new(15, 28), room17, new(15, 0), locked: false);
        room16.Exit(new(1, 14), locked: false);

        var room17ToRoom16 = room17.Portal(new(15, 0), room16, new(15, 28));
        var room17ToRoom18 = room17.Portal(new(29, 14), room18, new(1, 14));

        var room18ToRoom15 = room18.Portal(new(15, 0), room15, new(15, 28));
        var room18ToRoom19 = room18.Portal(new(28, 14), room19, new(1, 14));
        var room18ToRoom17 = room18.Portal(new(1, 14), room17, new(29, 14));

        room19.Portal(new(15, 0), room14, new(15, 28), locked: false);
        room19.Portal(new(28, 14), room20, new(1, 14), locked: false);
        room19.Portal(new(1, 14), room18, new(28, 14), locked: false);

        room20.Portal(new(15, 0), room13, new(15, 28), locked: false);
        room20.Portal(new(28, 14), room21, new(1, 14), locked: false);
        room20.Portal(new(1, 14), room19, new(28, 14), locked: false);

        var room21ToRoom12 = room21.Portal(new(15, 0), room12, new(15, 28));
        var room21ToRoom20 = room21.Portal(new(1, 14), room20, new(28, 14));

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        IRoom Scouts(IRoom room, short secondRow, params IMonster[] monsters) => room.Spawn(monsters)
            .OnKills(1, r => r.Spawn(Monster(79).At(22, 14)))
            .OnKills(3, r => r.Spawn(Monster(79).At(11, secondRow)))
            .OnKills(4, r => r.Spawn(Monster(223).At(13, 13)))
            .OnKills(5, r => r.Spawn(Monster(223).At(19, 21)));

        IRoom Bears(IRoom room, params IMonster[] monsters) => room.Spawn(monsters)
            .OnKills(1, r => r.Spawn(Monster(232).At(18, 15)))
            .OnKills(2, r => r.Spawn(Monster(200).At(15, 9)))
            .OnKills(4, r => r.Spawn(Monster(94).At(8, 8)))
            .OnKills(5, r => r.Spawn(Monster(94).At(10, 15)))
            .OnKills(6, r => r.Spawn(Monster(94).At(20, 20)));

        IRoom Wolves(IRoom room, params IMonster[] monsters) => room.Spawn(monsters)
            .OnKills(1, r => r.Spawn(Monster(79).At(14, 20)))
            .OnKills(3, r => r.Spawn(Monster(79).At(14, 9), Monster(217).At(17, 8)))
            .OnKills(4, r => r.Spawn(Monster(217).At(16, 10), Monster(217).At(17, 21)))
            .OnKills(6, r => r.Spawn(Monster(226).At(15, 14), Monster(229).At(16, 13)));

        Scouts(room2, 8, Monster(91).At(19, 15), Monster(79).At(17, 10).Bonus(), Monster(91).At(9, 10));

        Scouts(room3, 8, Monster(91).At(20, 16).Bonus(), Monster(79).At(17, 8), Monster(91).At(7, 12));

        room4.Spawn(Monster(92).At(13, 18), Monster(92).At(13, 16), Monster(92).At(15, 10).Bonus())
            .OnKills(1, r => r.Spawn(Monster(89).At(19, 12)))
            .OnKills(3, r => r.Spawn(Monster(89).At(19, 14)))
            .OnKills(5, r => r.Spawn(Monster(217).At(19, 7), Monster(217).At(20, 9)))
            .OnKills(7, r => r.Spawn(Monster(89).At(19, 17), Monster(217).At(20, 19)))
            .OnKills(8, r => r.Spawn(Monster(217).At(19, 22)))
            .OnCleared(r => r
                .OpenDoor(room4ToRoom7, room4ToRoom5, room4ToRoom3)
                .AddTime(TimeSpan.FromSeconds(100))
                .Say(LanguageKey.TIMESPACE_VICTORY_BONUS_TIME, 100 * r.ClockScale));

        Bears(room5, Monster(200).At(20, 16).Bonus(), Monster(200).At(17, 14), Monster(232).At(14, 9));

        room6.Spawn(Monster(223).At(15, 16).Bonus())
            .OnKills(1, r => r.Spawn(
                Monster(244).At(11, 11), Monster(244).At(15, 9), Monster(244).At(19, 11), Monster(244).At(22, 15)))
            .OnKills(2, r => r.Spawn(Monster(244).At(7, 15)))
            .OnCleared(r => r
                .OpenDoor(room6ToRoom7, room6ToRoom5, room6ToRoom9, room6ToRoom14)
                .Say(LanguageKey.TIMESPACE_ALL_MONSTERS_DEFEATED));

        Scouts(room7, 9, Monster(91).At(17, 12).Bonus(), Monster(79).At(20, 11), Monster(91).At(8, 9));

        Wolves(room8, Monster(79).At(19, 18).Bonus(), Monster(79).At(18, 13))
            .OnCleared(r => r
                .OpenDoor(room8ToRoom11, room8ToRoom9, room8ToRoom7)
                .AddTime(TimeSpan.FromSeconds(60))
                .Say(LanguageKey.TIMESPACE_WAY_IS_CLEAR_BONUS_TIME, 60 * r.ClockScale));

        Bears(room9, Monster(200).At(26, 14).Bonus(), Monster(200).At(13, 16), Monster(232).At(11, 16));

        room11.Spawn(
                Monster(89).At(20, 11), Monster(223).At(17, 18), Monster(223).At(17, 16), Monster(223).At(17, 21),
                Monster(217).At(15, 9), Monster(89).At(12, 21).Bonus(), Monster(223).At(11, 14), Monster(217).At(8, 20),
                Monster(89).At(7, 15))
            .Spawn(Item(1042).At(23, 5), Item(1042).At(24, 5))
            .OnCleared(r => r
                .OpenDoor(room11ToRoom10, room11ToRoom8)
                .AddTime(TimeSpan.FromSeconds(120))
                .Say(Game18NConstString.QuickMissionComplete));

        room12.Spawn(Monster(92).At(15, 19).Bonus(), Monster(92).At(17, 13), Monster(92).At(14, 9))
            .OnKills(1, r => r.Spawn(Monster(89).At(23, 12)))
            .OnKills(3, r => r.Spawn(Monster(89).At(22, 14)))
            .OnKills(5, r => r.Spawn(Monster(217).At(19, 7), Monster(217).At(20, 9)))
            .OnKills(7, r => r.Spawn(Monster(217).At(20, 19), Monster(89).At(22, 17)))
            .OnKills(8, r => r.Spawn(Monster(217).At(19, 22)))
            .OnCleared(r => r
                .OpenDoor(room12ToRoom13, room12ToRoom10, room12ToRoom21)
                .Say(LanguageKey.TIMESPACE_ALL_MONSTERS_DEFEATED));

        Bears(room13, Monster(200).At(26, 13), Monster(200).At(24, 17), Monster(232).At(13, 12).Bonus());

        room14.Spawn(Item(1042).At(25, 23))
            .OnEnter(r => r.Say(LanguageKey.TIMESPACE_CHOOSE_ONE_OF_FOUR_SEALED_KEYS));
        room14.KeyAt(new(15, 11), 1057).OnUse(r => r
            .Say(Game18NConstString.DoorOpenedSomewhere)
            .OpenDoor(room14ToRoom15, room14ToRoom19)
            .Say(Game18NConstString.FindKey)
            .Say(Game18NConstString.NewGoal));

        Scouts(room15, 8, Monster(91).At(21, 5).Bonus(), Monster(79).At(18, 7), Monster(91).At(6, 10));

        Bears(room16, Monster(200).At(19, 19), Monster(200).At(17, 11), Monster(232).At(17, 7).Bonus())
            .OnEnter(r => r.Say(LanguageKey.TIMESPACE_FIND_THE_TREASURE_AND_LEAVE));

        room17.Spawn(Item(1001).At(15, 20), Item(1001).At(13, 20), Item(1001).At(12, 20), Item(1001).At(10, 20))
            .OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(30)))
            .OnClockOut(r => r
                .OpenDoor(room17ToRoom16, room17ToRoom18)
                .Say(LanguageKey.TIMESPACE_PORTAL_HAS_OPENED)
                .Say(Game18NConstString.NewGoal));

        room18.Spawn(Monster(92).At(15, 19), Monster(92).At(15, 14).Bonus(), Monster(92).At(13, 10))
            .Spawn(Item(1059).At(25, 6))
            .OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(100)))
            .OnKills(1, r => r.Spawn(Monster(89).At(19, 12)))
            .OnKills(3, r => r.Spawn(Monster(89).At(19, 14)))
            .OnKills(5, r => r.Spawn(Monster(217).At(16, 9), Monster(217).At(19, 7)))
            .OnKills(7, r => r.Spawn(Monster(89).At(19, 17), Monster(217).At(20, 19)))
            .OnKills(8, r => r.Spawn(Monster(217).At(19, 22)))
            .OnCleared(r => r
                .StopRoomClock()
                .OpenDoor(room18ToRoom15, room18ToRoom17, room18ToRoom19)
                .AddTime(TimeSpan.FromSeconds(150))
                .Say(Game18NConstString.QuickMissionComplete));

        Scouts(room20, 8, Monster(91).At(21, 18).Bonus(), Monster(79).At(23, 5), Monster(91).At(4, 7));

        Wolves(room21, Monster(79).At(19, 18).Bonus(), Monster(79).At(18, 13))
            .Spawn(Item(1042).At(25, 24), Item(1042).At(24, 5))
            .OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(120)))
            .OnClockOut(r => r
                .OpenDoor(room21ToRoom12, room21ToRoom20)
                .AddTime(TimeSpan.FromSeconds(150))
                .Say(LanguageKey.TIMESPACE_VICTORY_BONUS_TIME, 150 * r.ClockScale)
                .Say(Game18NConstString.NewGoal));
    }
}

return new TimeSpace47();
