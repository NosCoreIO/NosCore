public class TimeSpace43 : TimeSpaceScript
{
    public TimeSpace43() : base(43, LanguageKey.TIMESPACE_43_TITLE)
    {
        Levels(53, 99);
        Start(21, 15);
        Requires(1012, 5);
        Lives(1);
        Clock(TimeSpan.FromSeconds(160));
        Objective(ObjectiveKind.UseObject, 1048, 1);
        Draw(530, 1);
        Draw(532, 1);
        Special(218, 1);
        Reward(2003, 2);
        Reward(1087, 1);
        Reputation(530);

        var room1 = Room(4303, 5, 0);
        var room2 = Room(4306, 5, 1);
        var room3 = Room(4310, 5, 2);
        var room4 = Room(4308, 4, 2);
        var room5 = Room(4312, 4, 3);
        var room6 = Room(4305, 5, 3);
        var room7 = Room(4309, 6, 3);
        var room8 = Room(4307, 6, 4);
        var room9 = Room(4309, 7, 4);
        var room10 = Room(4306, 7, 5);
        var room11 = Room(4306, 7, 6);

        room1.Portal(new(24, 36), room2, new(24, 3), locked: false);
        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.Portal(new(24, 3), room1, new(24, 36), locked: false);
        room2.Portal(new(24, 36), room3, new(24, 3), locked: false);

        var room3ToRoom2 = room3.Portal(new(24, 3), room2, new(24, 36));
        var room3ToRoom4 = room3.Portal(new(2, 20), room4, new(46, 18));

        room4.Portal(new(46, 18), room3, new(2, 20), locked: false);
        room4.Portal(new(24, 36), room5, new(24, 3), locked: false);

        room5.Portal(new(24, 3), room4, new(24, 36));
        var room5ToRoom6 = room5.Portal(new(46, 18), room6, new(2, 20));

        var room6ToRoom7 = room6.Portal(new(46, 18), room7, new(2, 20));
        var room6ToRoom5 = room6.Portal(new(2, 20), room5, new(46, 18));

        room7.Portal(new(24, 36), room8, new(24, 3), locked: false);
        room7.Portal(new(2, 20), room6, new(46, 18), locked: false);

        var room8ToRoom7 = room8.Portal(new(24, 3), room7, new(24, 36));
        var room8ToRoom9 = room8.Portal(new(46, 18), room9, new(2, 20));

        var room9ToRoom10 = room9.Portal(new(24, 36), room10, new(24, 3));
        var room9ToRoom8 = room9.Portal(new(2, 20), room8, new(46, 18));

        var room10ToRoom9 = room10.Portal(new(24, 3), room9, new(24, 36));
        var room10ToRoom11 = room10.Portal(new(24, 36), room11, new(24, 3));

        room11.Portal(new(24, 3), room10, new(24, 36), locked: false);
        room11.Exit(new(24, 36), locked: false);

        room2.OnEnter(r => r
            .Dialog(6169)
            .Say(Game18NConstString.NewGoal));

        room3.Spawn(Monster(134).At(24, 17).Bonus(), Monster(71).At(23, 13))
            .OnKills(2, r => r.Spawn(Monster(134).At(11, 17), Monster(88).At(13, 19)))
            .OnKills(3, r => r.Spawn(Monster(134).At(16, 13)))
            .OnKills(5, r => r.Spawn(Monster(92).At(17, 14), Monster(134).At(20, 14)))
            .OnKills(6, r => r.Spawn(Monster(88).At(23, 17)))
            .OnKills(7, r => r.Spawn(Monster(71).At(17, 24)))
            .OnCleared(r => r
                .OpenDoor(room3ToRoom2, room3ToRoom4)
                .AddTime(TimeSpan.FromSeconds(120))
                .Say(Game18NConstString.QuickMissionComplete));

        room5.Spawn(Monster(134).At(24, 17), Monster(71).At(24, 14).Bonus(), Monster(134).At(24, 10))
            .OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(100)))
            .OnKills(1, r => r.Spawn(Monster(88).At(13, 17)))
            .OnKills(3, r => r.Spawn(Monster(134).At(16, 13)))
            .OnKills(5, r => r.Spawn(Monster(134).At(20, 14), Monster(88).At(22, 17)))
            .OnKills(7, r => r.Spawn(Monster(92).At(15, 24), Monster(71).At(17, 24)))
            .OnCleared(r => r
                .StopRoomClock()
                .OpenDoor(room5ToRoom6)
                .AddTime(TimeSpan.FromSeconds(150))
                .Say(Game18NConstString.QuickMissionComplete));

        room6.Spawn(Monster(134).At(24, 17).Bonus())
            .OnKills(1, r => r.Spawn(Monster(134).At(11, 19), Monster(88).At(13, 17), Monster(71).At(24, 14)))
            .OnKills(4, r => r.Spawn(Monster(134).At(16, 13), Monster(88).At(20, 14), Monster(134).At(20, 24)))
            .OnKills(5, r => r.Spawn(Monster(71).At(17, 24)))
            .OnKills(6, r => r.Spawn(Monster(92).At(17, 12)))
            .OnCleared(r => r
                .OpenDoor(room6ToRoom7, room6ToRoom5)
                .AddTime(TimeSpan.FromSeconds(150))
                .Say(Game18NConstString.QuickMissionComplete));

        room8.Spawn(Monster(92).At(22, 16), Monster(71).At(19, 23).Bonus())
            .OnKills(2, r => r.Spawn(Monster(88).At(13, 17), Monster(134).At(16, 13), Monster(134).At(24, 10)))
            .OnKills(4, r => r.Spawn(Monster(71).At(24, 14)))
            .OnKills(5, r => r.Spawn(Monster(134).At(24, 17)))
            .OnKills(7, r => r.Spawn(Monster(134).At(20, 14), Monster(88).At(20, 24)))
            .OnCleared(r => r
                .OpenDoor(room8ToRoom7, room8ToRoom9)
                .AddTime(TimeSpan.FromSeconds(150))
                .Say(Game18NConstString.QuickMissionComplete));

        room9.Spawn(Monster(134).At(23, 16), Monster(88).At(22, 17), Monster(134).At(20, 14).Bonus())
            .Spawn(Item(1042).At(36, 19))
            .OnKills(3, r => r.Spawn(Monster(88).At(13, 17), Monster(134).At(16, 12), Monster(71).At(17, 23)))
            .OnKills(5, r => r.Spawn(Monster(134).At(24, 24)))
            .OnKills(6, r => r.Spawn(Monster(71).At(24, 14)))
            .OnKills(7, r => r.Spawn(Monster(92).At(17, 24)))
            .OnCleared(r => r
                .OpenDoor(room9ToRoom8, room9ToRoom10)
                .AddTime(TimeSpan.FromSeconds(150))
                .Say(Game18NConstString.QuickMissionComplete));

        room10.Spawn(Monster(134).At(24, 17).Bonus())
            .OnKills(1, r => r.Spawn(Monster(71).At(24, 14)))
            .OnKills(2, r => r.Spawn(Monster(134).At(24, 10)))
            .OnKills(3, r => r.Spawn(Monster(88).At(13, 17), Monster(134).At(16, 13), Monster(71).At(17, 24)))
            .OnKills(5, r => r.Spawn(Monster(134).At(20, 14), Monster(88).At(20, 24)))
            .OnKills(7, r => r.Spawn(Monster(92).At(22, 16)))
            .OnCleared(r => r
                .OpenDoor(room10ToRoom9, room10ToRoom11)
                .AddTime(TimeSpan.FromSeconds(150))
                .Say(Game18NConstString.QuickMissionComplete));

        room11.OnEnter(r => r
            .Dialog(6166)
            .Say(Game18NConstString.NewGoal));
        room11.Sculpture(new(33, 25), 1048, 1049).OnUse(r => r
            .Say(Game18NConstString.ObjectHasBeenMoved)
            .Dialog(6170)
            .Succeed());
    }
}

return new TimeSpace43();
