public class TimeSpace53 : TimeSpaceScript
{
    public TimeSpace53() : base(53, LanguageKey.TIMESPACE_53_TITLE)
    {
        Levels(60, 99);
        Start(10, 8);
        Requires(1012, 6);
        Lives(2);
        Clock(TimeSpan.FromSeconds(300));
        Objective(ObjectiveKind.CollectItem, 1059, 1);
        Special(1016, 3);
        Reward(2131, 4);
        Reward(1087, 1);
        Reputation(600);

        var room1 = Room(4814, 0, 6);
        var room2 = Room(4800, 1, 6);
        var room3 = Room(4812, 1, 5);
        var room4 = Room(4801, 2, 5);
        var room5 = Room(4801, 3, 5);
        var room6 = Room(4801, 4, 5);
        var room7 = Room(4809, 5, 5);
        var room8 = Room(4804, 5, 6);
        var room9 = Room(4800, 4, 6);
        var room10 = Room(4800, 3, 6);
        var room11 = Room(4800, 2, 6);
        var room12 = Room(4802, 1, 7);
        var room13 = Room(4800, 2, 7);
        var room14 = Room(4811, 1, 8);
        var room15 = Room(4803, 2, 8);
        var room16 = Room(4803, 3, 8);
        var room17 = Room(4800, 3, 7);
        var room18 = Room(4803, 4, 8);
        var room19 = Room(4800, 4, 7);
        var room20 = Room(4810, 5, 8);
        var room21 = Room(4804, 5, 7);

        room1.Portal(new(29, 14), room2, new(1, 14), locked: false);

        room2.Portal(new(15, 1), room3, new(15, 28), locked: false);
        room2.Portal(new(28, 14), room11, new(1, 14), locked: false);
        room2.Portal(new(15, 28), room12, new(15, 0), locked: false);
        room2.Portal(new(1, 14), room1, new(29, 14), locked: false);

        room3.Portal(new(29, 14), room4, new(1, 14), locked: false);
        room3.Portal(new(15, 28), room2, new(15, 1), locked: false);

        var room4ToRoom5 = room4.Portal(new(29, 14), room5, new(1, 14));
        var room4ToRoom11 = room4.Portal(new(15, 28), room11, new(15, 1));
        var room4ToRoom3 = room4.Portal(new(1, 14), room3, new(29, 14));

        room5.Portal(new(29, 14), room6, new(1, 14), locked: false);
        room5.Portal(new(15, 28), room10, new(15, 1), locked: false);
        room5.Portal(new(1, 14), room4, new(29, 14), locked: false);

        room6.Portal(new(29, 14), room7, new(1, 14), locked: false);
        room6.Portal(new(15, 28), room9, new(15, 1), locked: false);
        room6.Portal(new(1, 14), room5, new(29, 14), locked: false);

        var room7ToRoom8 = room7.Portal(new(15, 28), room8, new(15, 0));
        var room7ToRoom6 = room7.Portal(new(1, 14), room6, new(29, 14));

        room8.Portal(new(15, 0), room7, new(15, 28), locked: false);
        room8.Portal(new(15, 28), room21, new(15, 0), locked: false);
        room8.Portal(new(1, 14), room9, new(28, 14), locked: false);

        room9.Portal(new(15, 1), room6, new(15, 28), locked: false);
        room9.Portal(new(28, 14), room8, new(1, 14), locked: false);
        room9.Portal(new(15, 28), room19, new(15, 1), locked: false);
        room9.Portal(new(1, 14), room10, new(28, 14), locked: false);

        var room10ToRoom5 = room10.Portal(new(15, 1), room5, new(15, 28));
        var room10ToRoom9 = room10.Portal(new(28, 14), room9, new(1, 14));
        var room10ToRoom17 = room10.Portal(new(15, 28), room17, new(15, 1));
        var room10ToRoom11 = room10.Portal(new(1, 14), room11, new(28, 14));

        room11.Portal(new(15, 1), room4, new(15, 28), locked: false);
        room11.Portal(new(28, 14), room10, new(1, 14), locked: false);
        room11.Portal(new(15, 28), room13, new(15, 1), locked: false);
        room11.Portal(new(1, 14), room2, new(28, 14), locked: false);

        room12.Portal(new(15, 0), room2, new(15, 28), locked: false);
        room12.Portal(new(29, 14), room13, new(1, 14), locked: false);
        room12.Portal(new(15, 28), room14, new(15, 0), locked: false);

        room13.Portal(new(15, 1), room11, new(15, 28));
        room13.Portal(new(28, 14), room17, new(1, 14));
        var room13ToRoom15 = room13.Portal(new(15, 28), room15, new(15, 0));
        var room13ToRoom12 = room13.Portal(new(1, 14), room12, new(29, 14));

        var room14ToRoom12 = room14.Portal(new(15, 0), room12, new(15, 28));
        var room14ToRoom15 = room14.Portal(new(29, 14), room15, new(1, 14));

        room15.Portal(new(15, 0), room13, new(15, 28), locked: false);
        room15.Portal(new(28, 14), room16, new(1, 14), locked: false);
        room15.Portal(new(1, 14), room14, new(29, 14), locked: false);

        room16.Portal(new(15, 0), room17, new(15, 28), locked: false);
        room16.Portal(new(28, 14), room18, new(1, 14), locked: false);
        room16.Portal(new(1, 14), room15, new(28, 14), locked: false);

        room17.Portal(new(15, 1), room10, new(15, 28), locked: false);
        room17.Portal(new(28, 14), room19, new(1, 14), locked: false);
        room17.Portal(new(15, 28), room16, new(15, 0), locked: false);
        room17.Portal(new(1, 14), room13, new(28, 14), locked: false);

        room18.Portal(new(15, 0), room19, new(15, 28), locked: false);
        room18.Portal(new(28, 14), room20, new(1, 14), locked: false);
        room18.Portal(new(1, 14), room16, new(28, 14), locked: false);

        var room19ToRoom9 = room19.Portal(new(15, 1), room9, new(15, 28));
        var room19ToRoom21 = room19.Portal(new(28, 14), room21, new(1, 14));
        var room19ToRoom18 = room19.Portal(new(15, 28), room18, new(15, 0));
        var room19ToRoom17 = room19.Portal(new(1, 14), room17, new(28, 14));

        var room20ToRoom21 = room20.Portal(new(15, 0), room21, new(15, 28));
        var room20ToRoom18 = room20.Portal(new(1, 14), room18, new(28, 14));
        var room20Lever1 = room20.Lever(new(15, 15));

        room21.Portal(new(15, 0), room8, new(15, 28), locked: false);
        room21.Portal(new(15, 28), room20, new(15, 0), locked: false);
        room21.Portal(new(1, 14), room19, new(28, 14), locked: false);

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        IRoom Guards(IRoom room, short thirdRow, params IMonster[] monsters) => room.Spawn(monsters)
            .OnKills(3, r => r.Spawn(Monster(245).At(15, thirdRow)))
            .OnKills(4, r => r.Spawn(Monster(233).At(15, 8)))
            .OnKills(5, r => r.Spawn(Monster(215).At(19, 12)))
            .OnKills(7, r => r.Spawn(Monster(215).At(15, 12), Monster(215).At(17, 17)));

        IRoom Sentries(IRoom room, short secondColumn, params IMonster[] monsters) => room.Spawn(monsters)
            .OnKills(1, r => r.Spawn(Monster(215).At(secondColumn, 10)))
            .OnKills(2, r => r.Spawn(Monster(236).At(10, 20)));

        Sentries(room3, 20, Monster(214).At(21, 18), Monster(204).At(9, 17).Bonus(), Monster(214).At(11, 8));

        Guards(room4, 18, Monster(204).At(17, 14).Bonus(), Monster(201).At(13, 15), Monster(204).At(12, 12), Monster(201).At(10, 12))
            .OnCleared(r => r
                .OpenDoor(room4ToRoom5, room4ToRoom11, room4ToRoom3)
                .AddTime(TimeSpan.FromSeconds(60))
                .Say(LanguageKey.TIMESPACE_ALL_MONSTERS_DEFEATED));

        room5.Spawn(Monster(236).At(20, 12), Monster(236).At(14, 9), Monster(236).At(14, 15).Bonus());

        room6.Spawn(Item(1059).At(8, 13))
            .OnItemCollected(1059, r => r.Succeed());

        Guards(room7, 18, Monster(204).At(17, 13).Bonus(), Monster(201).At(13, 14), Monster(204).At(10, 14), Monster(201).At(10, 12))
            .Spawn(Item(1042).At(23, 24), Item(1042).At(24, 5), Item(1042).At(25, 24), Item(1042).At(25, 5))
            .OnCleared(r => r
                .OpenDoor(room7ToRoom8, room7ToRoom6)
                .AddTime(TimeSpan.FromSeconds(100))
                .Say(Game18NConstString.QuickMissionComplete));

        room8.Spawn(Monster(236).At(22, 21).Bonus(), Monster(236).At(11, 14), Monster(236).At(11, 22));

        Guards(room10, 15, Monster(204).At(17, 14), Monster(201).At(13, 15).Bonus(), Monster(204).At(12, 12), Monster(201).At(10, 11))
            .OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(120)))
            .OnCleared(r => r
                .StopRoomClock()
                .OpenDoor(room10ToRoom5, room10ToRoom9, room10ToRoom17, room10ToRoom11)
                .AddTime(TimeSpan.FromSeconds(120))
                .Say(LanguageKey.TIMESPACE_ALL_MONSTERS_DEFEATED));

        Sentries(room11, 20, Monster(214).At(24, 19).Bonus(), Monster(204).At(21, 14), Monster(214).At(12, 5));

        room12.Spawn(Monster(236).At(14, 22).Bonus(), Monster(236).At(14, 14), Monster(236).At(18, 23))
            .OnKills(2, r => r.Spawn(Monster(236).At(10, 13), Monster(236).At(16, 10)));

        room13.Spawn(
                Monster(204).At(21, 12), Monster(204).At(19, 18), Monster(204).At(18, 14), Monster(204).At(18, 7).Bonus(),
                Monster(204).At(14, 11), Monster(204).At(11, 7), Monster(204).At(9, 13), Monster(204).At(7, 16))
            .OnEnter(r => r.Say(LanguageKey.TIMESPACE_CHOOSE_ONE_OF_THREE_KEYS));
        room13.KeyAt(new(9, 16), 1057).OnUse(r => r
            .Say(Game18NConstString.DoorOpenedSomewhere)
            .OpenDoor(room13ToRoom12, room13ToRoom15)
            .Say(Game18NConstString.FindKey)
            .Say(Game18NConstString.NewGoal));

        Guards(room14, 18, Monster(204).At(17, 14), Monster(201).At(13, 15).Bonus(), Monster(204).At(11, 13), Monster(201).At(12, 10))
            .Spawn(Item(1042).At(6, 13), Item(1042).At(6, 15))
            .OnCleared(r => r
                .OpenDoor(room14ToRoom12, room14ToRoom15)
                .AddTime(TimeSpan.FromSeconds(100))
                .Say(Game18NConstString.QuickMissionComplete));

        room15.Spawn(Monster(236).At(13, 10), Monster(236).At(18, 6).Bonus());

        Sentries(room16, 17, Monster(214).At(21, 23), Monster(204).At(12, 12), Monster(214).At(14, 3).Bonus());

        room19.Spawn(Monster(215).At(21, 8), Monster(215).At(14, 11), Monster(215).At(11, 9).Bonus())
            .Spawn(Item(1042).At(20, 19), Item(1042).At(8, 18))
            .OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(60)))
            .OnClockOut(r => r
                .OpenDoor(room19ToRoom21, room19ToRoom17, room19ToRoom9, room19ToRoom18)
                .Say(LanguageKey.TIMESPACE_PORTAL_HAS_OPENED)
                .AddTime(TimeSpan.FromSeconds(150))
                .Say(Game18NConstString.NewGoal));

        room20.Spawn(
                Monster(204).At(17, 13).Bonus(), Monster(204).At(16, 15), Monster(204).At(17, 14), Monster(201).At(13, 15),
                Monster(204).At(12, 12), Monster(201).At(10, 12))
            .Spawn(Item(1042).At(21, 20), Item(1042).At(23, 19), Item(1042).At(23, 20))
            .OnKills(3, r => r.Spawn(Monster(245).At(15, 18)))
            .OnKills(4, r => r.Spawn(Monster(233).At(15, 8)))
            .OnKills(5, r => r.Spawn(Monster(215).At(19, 12), Monster(215).At(19, 12), Monster(215).At(19, 12)))
            .OnKills(7, r => r.Spawn(
                Monster(215).At(15, 12), Monster(215).At(17, 17), Monster(215).At(17, 17), Monster(215).At(17, 17)));
        room20Lever1.OnUse(r => r
            .OpenDoor(room20ToRoom21, room20ToRoom18)
            .AddTime(TimeSpan.FromSeconds(120))
            .Say(Game18NConstString.NewGoal));
    }
}

return new TimeSpace53();
