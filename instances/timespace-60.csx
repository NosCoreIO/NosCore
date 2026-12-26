public class TimeSpace60 : TimeSpaceScript
{
    public TimeSpace60() : base(60, LanguageKey.TIMESPACE_60_TITLE)
    {
        Levels(64, 99);
        Start(9, 6);
        Requires(1012, 6);
        Lives(2);
        ProtectNpc();
        Objective(ObjectiveKind.UseObject, 1048, 8);
        Special(216, 1);
        Reward(1013, 1);
        Reward(1087, 1);
        Reputation(960);

        var room1 = Room(4715, 0, 5);
        var room2 = Room(4705, 1, 5);
        var room3 = Room(4704, 2, 5);
        var room4 = Room(4705, 3, 5);
        var room5 = Room(4709, 4, 5);
        var room6 = Room(4707, 4, 6);
        var room7 = Room(4702, 4, 7);
        var room8 = Room(4702, 3, 7);
        var room9 = Room(4711, 2, 7);
        var room10 = Room(4707, 2, 6);
        var room11 = Room(4716, 3, 6);
        var room12 = Room(2105, 5, 7);
        var room13 = Room(2105, 6, 7);
        var room14 = Room(4707, 6, 8);
        var room15 = Room(4707, 6, 9);


        room1.Portal(new(17, 9), room2, new(0, 9), locked: false);

        var room2ToRoom3 = room2.Portal(new(17, 9), room3, new(0, 9));
        room2.Portal(new(0, 9), room1, new(17, 9));

        room3.Portal(new(17, 9), room4, new(0, 9), locked: false);
        room3.Portal(new(8, 17), room10, new(8, 0), locked: false);
        room3.Portal(new(0, 9), room2, new(17, 9), locked: false);

        room4.Portal(new(17, 9), room5, new(0, 9), locked: false);
        room4.Portal(new(0, 9), room3, new(17, 9), locked: false);

        room5.Portal(new(8, 17), room6, new(8, 0), locked: false);
        room5.Portal(new(0, 9), room4, new(17, 9), locked: false);

        room6.Portal(new(8, 0), room5, new(8, 17), locked: false);
        room6.Portal(new(8, 17), room7, new(8, 0), locked: false);

        room7.Portal(new(8, 0), room6, new(8, 17), locked: false);
        var room7ToRoom12 = room7.Portal(new(17, 9), room12, new(7, 25));
        room7.Portal(new(0, 9), room8, new(17, 9), locked: false);

        room8.Portal(new(8, 0), room11, new(8, 17), locked: false);
        room8.Portal(new(17, 9), room7, new(0, 9), locked: false);
        room8.Portal(new(0, 9), room9, new(17, 9), locked: false);

        room9.Portal(new(8, 0), room10, new(8, 17), locked: false);
        room9.Portal(new(17, 9), room8, new(0, 9), locked: false);

        room10.Portal(new(8, 0), room3, new(8, 17), locked: false);
        room10.Portal(new(8, 17), room9, new(8, 0), locked: false);

        room11.Portal(new(8, 17), room8, new(8, 0), locked: false);

        var room12ToRoom13 = room12.Portal(new(41, 25), room13, new(7, 25));
        room12.Portal(new(7, 25), room7, new(17, 9));

        var room13ToRoom14 = room13.Portal(new(24, 43), room14, new(8, 0));
        room13.Portal(new(7, 25), room12, new(41, 25));

        room14.Portal(new(8, 0), room13, new(24, 43));

        var room14ToRoom15 = room14.Portal(new(8, 17), room15, new(8, 0));

        room15.Portal(new(8, 0), room14, new(8, 17), locked: false);
        room15.Exit(new(8, 17), locked: false);

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.OnEnter(r => r.Say(LanguageKey.TIMESPACE_DESTINY_ROOM_CHOOSE_KEY));
        room2.KeyAt(new(10, 9), 1057).OnUse(r => r
            .Say(Game18NConstString.DoorOpenedSomewhere)
            .Spawn(Monster(246).At(15, 12), Monster(246).At(15, 8), Monster(246).At(13, 8), Monster(246).At(12, 12),
                Monster(246).At(9, 8), Monster(246).At(8, 12), Monster(246).At(6, 12), Monster(246).At(6, 8),
                Monster(246).At(4, 12), Monster(246).At(3, 8), Monster(246).At(2, 12), Monster(246).At(0, 12))
            .Say(Game18NConstString.FindKey)
            .Say(Game18NConstString.NewGoal));
        room2.OnCleared(r => r
            .Unlock(room2ToRoom3)
            .Say(Game18NConstString.QuickMissionComplete));

        room3.Spawn(Npc(326).At(2, 10).Protected().Escort(), Npc(329).At(3, 10).Protected().Escort(), Npc(335).At(2, 9).Protected().Escort())
            .OnEnter(r => r
                .Say(LanguageKey.TIMESPACE_DISCIPLINE_ROOM)
                .Dialog(6300)
                .Say(Game18NConstString.NewGoal));

        room4.Spawn(Monster(261).At(12, 12), Monster(246).At(5, 10))
            .OnKills(1, r => r.Spawn(Monster(237).At(5, 9), Monster(237).At(12, 9)));

        room5.Spawn(Monster(225).At(9, 15), Monster(225).At(8, 12), Monster(225).At(7, 9), Monster(225).At(5, 11),
            Monster(225).At(2, 7));

        room6.Spawn(Monster(243).At(9, 15), Monster(243).At(11, 9), Monster(243).At(9, 2), Monster(243).At(8, 6),
            Monster(258).At(6, 14), Monster(258).At(6, 13), Monster(258).At(6, 12), Monster(258).At(5, 14),
            Monster(258).At(5, 13), Monster(258).At(5, 12));

        room7.OnEnter(r => r.Say(LanguageKey.TIMESPACE_IS_THE_EXIT_HERE));

        room8.Spawn(Monster(246).At(14, 10), Monster(246).At(10, 4), Monster(246).At(4, 9));

        room9.Spawn(Monster(237).At(11, 3), Monster(258).At(10, 10), Monster(237).At(9, 3), Monster(258).At(8, 8),
                Monster(237).At(6, 3))
            .OnKills(1, r => r.Spawn(Monster(237).At(15, 10)))
            .OnKills(2, r => r.Spawn(Monster(237).At(13, 6), Monster(237).At(15, 8)));

        room10.Spawn(Monster(234).At(11, 12), Monster(234).At(10, 15), Monster(234).At(10, 9), Monster(234).At(7, 2),
            Monster(234).At(6, 15), Monster(234).At(6, 4));

        room11.Spawn(Monster(262).At(8, 13));

        var objects = new[]
        {
            room4.Sculpture(new(9, 7), 1048, 1049),
            room5.Sculpture(new(10, 7), 1048, 1049),
            room6.Sculpture(new(7, 13), 1048, 1049),
            room7.Sculpture(new(9, 8), 1048, 1049),
            room8.Sculpture(new(9, 7), 1048, 1049),
            room9.Sculpture(new(8, 9), 1048, 1049),
            room10.Sculpture(new(11, 9), 1048, 1049),
            room11.Sculpture(new(8, 8), 1048, 1049)
        };
        foreach (var sculpture in objects)
        {
            sculpture.OnUse(r =>
            {
                r.Say(Game18NConstString.ObjectHasBeenMoved).Say(Game18NConstString.NewGoal);
                if (Array.TrueForAll(objects, r.WasUsed))
                {
                    r.Unlock(room7ToRoom12)
                        .Say(LanguageKey.TIMESPACE_DISCIPLINE_ROOM_DONE)
                        .Say(Game18NConstString.NewGoal);
                }
            });
        }

        room12.Spawn(Item(1042).At(24, 35), Item(1042).At(39, 9), Item(1042).At(24, 14))
            .OnEnter(r => r
                .Dialog(6301)
                .Say(LanguageKey.TIMESPACE_PATIENCE_ROOM))
            .OnDialogClosed(6301, r => r
                .Spawn(Monster(245).At(33, 33))
                .StartRoomClock(TimeSpan.FromSeconds(300))
                .Say(Game18NConstString.NewGoal))
            .Every(TimeSpan.FromSeconds(30), r => r
                .Spawn(Monster(237).Anywhere().Count(4), Monster(243).Anywhere().Count(3), Monster(245).Anywhere().Count(2))
                .Say(Game18NConstString.EnemiesReinforcements), times: 10)
            .OnClockOut(r => r
                .Unlock(room12ToRoom13)
                .Say(LanguageKey.TIMESPACE_PATIENCE_ROOM_DONE)
                .Say(Game18NConstString.NewGoal));

        room13.Spawn(Item(1042).At(27, 43), Item(1042).At(10, 16))
            .OnEnter(r => r
                .Dialog(6302)
                .Say(LanguageKey.TIMESPACE_WARRIOR_ROOM))
            .OnDialogClosed(6302, r => r
                .Spawn(Monster(214).At(40, 29), Monster(214).At(29, 19), Monster(214).At(25, 27), Monster(214).At(23, 39),
                    Monster(214).At(18, 34), Monster(221).At(34, 34))
                .Say(Game18NConstString.NewGoal))
            .OnKills(1, r => r.Spawn(Monster(214).At(10, 10)))
            .OnKills(2, r => r.Spawn(Monster(214).At(19, 25), Monster(214).At(21, 14)))
            .OnKills(3, r => r.Spawn(Monster(214).At(29, 43)))
            .OnKills(4, r => r.Spawn(Monster(218).At(21, 34), Monster(218).At(22, 29)))
            .OnKills(5, r => r.Spawn(Monster(218).At(25, 25)))
            .OnKills(6, r => r.Spawn(Monster(218).At(36, 23)))
            .OnCleared(r => r
                .Unlock(room13ToRoom14)
                .Say(LanguageKey.TIMESPACE_WARRIOR_ROOM_DONE));

        room14.Spawn(Item(1042).At(5, 15))
            .OnEnter(r => r
                .Dialog(6303)
                .Say(LanguageKey.TIMESPACE_SORROW_ROOM)
                .StartRoomClock(TimeSpan.FromSeconds(240)))
            .OnDialogClosed(6303, r => r
                .Spawn(Monster(241).At(10, 9))
                .Say(Game18NConstString.NewGoal))
            .OnKills(1, r => r.Spawn(Monster(243).At(9, 6), Monster(243).At(9, 12)))
            .OnKills(2, r => r.Spawn(Monster(261).At(7, 4), Monster(261).At(7, 14), Monster(261).At(10, 6), Monster(261).At(11, 13)))
            .OnKills(3, r => r.Spawn(Monster(262).At(6, 5), Monster(262).At(6, 13), Monster(262).At(9, 4), Monster(262).At(9, 10),
                Monster(262).At(9, 14), Monster(262).At(11, 8), Monster(262).At(11, 15), Monster(262).At(12, 11)))
            .OnCleared(r => r
                .Unlock(room14ToRoom15)
                .Say(LanguageKey.TIMESPACE_SORROW_ROOM_DONE)
                .StopRoomClock());

        room15.OnEnter(r => r
            .Dialog(6304)
            .Say(Game18NConstString.NewGoal));
    }
}

return new TimeSpace60();
