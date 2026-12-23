public class TimeSpace48 : TimeSpaceScript
{
    public TimeSpace48() : base(48, LanguageKey.TIMESPACE_48_TITLE)
    {
        Levels(57, 99);
        Start(16, 14);
        Requires(1012, 5);
        Lives(2);
        Clock(TimeSpan.FromSeconds(200));
        Special(1011, 99);
        Reward(2003, 4);
        Reward(1087, 1);
        Reputation(570);

        var room1 = Room(4303, 0, 7);
        var room2 = Room(4306, 0, 8);
        var room3 = Room(4306, 0, 9);
        var room4 = Room(4307, 0, 10);
        var room5 = Room(4310, 1, 10);
        var room6 = Room(4306, 1, 9);
        var room7 = Room(4308, 1, 8);
        var room8 = Room(4309, 2, 8);
        var room9 = Room(4306, 2, 9);
        var room10 = Room(4307, 2, 10);
        var room11 = Room(4310, 3, 10);
        var room12 = Room(4306, 3, 9);
        var room13 = Room(4308, 3, 8);
        var room14 = Room(4309, 4, 8);
        var room15 = Room(4306, 4, 9);
        var room16 = Room(4307, 4, 10);
        var room17 = Room(4310, 5, 10);
        var room18 = Room(4306, 5, 9);
        var room19 = Room(4308, 5, 8);
        var room20 = Room(4309, 6, 8);
        var room21 = Room(4306, 6, 9);

        room1.Portal(new(24, 36), room2, new(24, 3), locked: false);
        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.Portal(new(24, 3), room1, new(24, 36), locked: false);
        room2.Portal(new(24, 36), room3, new(24, 3), locked: false);

        room3.Portal(new(24, 3), room2, new(24, 36), locked: false);
        room3.Portal(new(24, 36), room4, new(24, 3), locked: false);

        room4.Portal(new(24, 3), room3, new(24, 36), locked: false);
        room4.Portal(new(46, 18), room5, new(2, 20), locked: false);

        room5.Portal(new(24, 3), room6, new(24, 36), locked: false);
        room5.Portal(new(2, 20), room4, new(46, 18), locked: false);

        var room6ToRoom7 = room6.Portal(new(24, 3), room7, new(24, 36));
        var room6ToRoom5 = room6.Portal(new(24, 36), room5, new(24, 3));

        room7.Portal(new(46, 18), room8, new(2, 20), locked: false);
        room7.Portal(new(24, 36), room6, new(24, 3), locked: false);

        room8.Portal(new(24, 36), room9, new(24, 3), locked: false);
        room8.Portal(new(2, 20), room7, new(46, 18), locked: false);

        var room9ToRoom8 = room9.Portal(new(24, 3), room8, new(24, 36));
        var room9ToRoom10 = room9.Portal(new(24, 36), room10, new(24, 3));

        room10.Portal(new(24, 3), room9, new(24, 36), locked: false);
        room10.Portal(new(46, 18), room11, new(2, 20), locked: false);

        room11.Portal(new(24, 3), room12, new(24, 36), locked: false);
        room11.Portal(new(2, 20), room10, new(46, 18), locked: false);

        var room12ToRoom13 = room12.Portal(new(24, 3), room13, new(24, 36));
        var room12ToRoom11 = room12.Portal(new(24, 36), room11, new(24, 3));

        room13.Portal(new(46, 18), room14, new(2, 20), locked: false);
        room13.Portal(new(24, 36), room12, new(24, 3), locked: false);

        room14.Portal(new(24, 36), room15, new(24, 3), locked: false);
        room14.Portal(new(2, 20), room13, new(46, 18), locked: false);

        var room15ToRoom14 = room15.Portal(new(24, 3), room14, new(24, 36));
        var room15ToRoom16 = room15.Portal(new(24, 36), room16, new(24, 3));

        room16.Portal(new(24, 3), room15, new(24, 36), locked: false);
        room16.Portal(new(46, 18), room17, new(2, 20), locked: false);

        room17.Portal(new(24, 3), room18, new(24, 36), locked: false);
        room17.Portal(new(2, 20), room16, new(46, 18), locked: false);

        var room18ToRoom19 = room18.Portal(new(24, 3), room19, new(24, 36));
        var room18ToRoom17 = room18.Portal(new(24, 36), room17, new(24, 3));
        var room18Lever1 = room18.Lever(new(24, 18));

        room19.Portal(new(46, 18), room20, new(2, 20), locked: false);
        room19.Portal(new(24, 36), room18, new(24, 3), locked: false);

        room20.Portal(new(2, 20), room19, new(46, 18), locked: false);
        room20.Portal(new(24, 36), room21, new(24, 3), locked: false);

        room21.Portal(new(24, 3), room20, new(24, 36), locked: false);
        room21.Exit(new(24, 36), locked: false);
        room21.OnEnter(r => r.Dialog(6246));

        room2.OnEnter(r => r.Dialog(6238));

        room3.Spawn(
            Monster(154).At(29, 26).Bonus(),
            Monster(154).At(24, 17),
            Monster(154).At(23, 25));

        room4.Spawn(
            Monster(154).At(30, 26).Bonus(),
            Monster(154).At(23, 18).OnDeath(r => r.Spawn(Monster(154).At(30, 13))),
            Monster(154).At(25, 13),
            Monster(154).At(19, 13).OnDeath(r => r.Spawn(Monster(154).At(19, 24))));

        room5.Spawn(Monster(154).At(26, 25).Bonus().OnDeath(r => r.Spawn(
                    Monster(154).At(24, 15).OnDeath(r => r.Spawn(Monster(154).At(36, 22))),
                    Monster(154).At(33, 15))));

        room6.Spawn(
            Monster(235).At(23, 15).Bonus(),
            Monster(235).At(16, 14).OnDeath(r => r.Spawn(Monster(244).At(19, 14).OnDeath(r => r.Spawn(Monster(244).At(24, 19).OnDeath(r => r.Spawn(
                                    Monster(95).At(24, 13).OnDeath(r => r.Spawn(Monster(95).At(28, 13))),
                                    Monster(235).At(24, 17),
                                    Monster(235).At(36, 17))))))),
            Monster(235).At(15, 15))
            .OnCleared(r => r
                .OpenDoor(room6ToRoom7, room6ToRoom5)
                .AddTime(TimeSpan.FromSeconds(180))
                .Dialog(6239));

        room7.Spawn(
            Monster(154).At(25, 24).Bonus(),
            Monster(154).At(27, 26).OnDeath(r => r.Spawn(
                    Monster(154).At(16, 24),
                    Monster(154).At(19, 26),
                    Monster(154).At(25, 14),
                    Monster(154).At(25, 22))));

        room8.Spawn(
            Monster(154).At(36, 14).Bonus(),
            Monster(154).At(24, 28),
            Monster(154).At(24, 17),
            Monster(154).At(19, 23).OnDeath(r => r.Spawn(Monster(154).At(36, 22))));

        room9.Spawn(
            Monster(235).At(26, 14),
            Monster(235).At(18, 15).OnDeath(r => r.Spawn(Monster(244).At(19, 14).OnDeath(r => r.Spawn(Monster(244).At(24, 19).OnDeath(r => r.Spawn(
                                    Monster(95).At(24, 13),
                                    Monster(235).At(24, 17).OnDeath(r => r.Spawn(Monster(95).At(28, 13))),
                                    Monster(235).At(36, 17))))))),
            Monster(235).At(14, 15).Bonus())
            .OnCleared(r => r
                .OpenDoor(room9ToRoom8, room9ToRoom10)
                .Say(Game18NConstString.QuickMissionComplete)
                .AddTime(TimeSpan.FromSeconds(180)));

        room9.Spawn(Item(1042).At(36, 20));

        room10.Spawn(
            Monster(154).At(21, 21),
            Monster(154).At(29, 23).OnDeath(r => r.Spawn(
                    Monster(154).At(28, 14),
                    Monster(154).At(34, 14))),
            Monster(154).At(23, 15),
            Monster(154).At(18, 27).Bonus().OnDeath(r => r.Spawn(Monster(154).At(16, 14))));

        room11.Spawn(
            Monster(154).At(32, 24),
            Monster(154).At(17, 26).Bonus().OnDeath(r => r.Spawn(Monster(154).At(24, 17).OnDeath(r => r.Spawn(Monster(154).At(24, 14).OnDeath(r => r.Spawn(Monster(154).At(31, 25))))))));

        room12.Spawn(
            Monster(235).At(26, 16).Bonus(),
            Monster(235).At(19, 15).OnDeath(r => r.Spawn(Monster(244).At(19, 14).OnDeath(r => r.Spawn(Monster(244).At(24, 19).OnDeath(r => r.Spawn(
                                    Monster(95).At(24, 13).OnDeath(r => r.Spawn(Monster(95).At(28, 13))),
                                    Monster(235).At(24, 17),
                                    Monster(235).At(36, 17))))))),
            Monster(235).At(14, 15))
            .OnEnter(r => r.Dialog(6240))
            .OnCleared(r => r
                .OpenDoor(room12ToRoom13, room12ToRoom11)
                .Say(Game18NConstString.QuickMissionComplete)
                .AddTime(TimeSpan.FromSeconds(160)));

        room13.Spawn(
            Monster(154).At(28, 22).OnDeath(r => r.Spawn(Monster(154).At(24, 13))),
            Monster(154).At(24, 31),
            Monster(154).At(20, 26).Bonus(),
            Monster(154).At(24, 16),
            Monster(154).At(32, 24));

        room14.OnEnter(r => r.Dialog(6241));

        room15.Spawn(
            Monster(235).At(25, 15),
            Monster(235).At(18, 15).OnDeath(r => r.Spawn(Monster(244).At(19, 14))),
            Monster(235).At(14, 15).Bonus().OnDeath(r => r.Spawn(Monster(244).At(24, 19).OnDeath(r => r.Spawn(
                            Monster(95).At(24, 13),
                            Monster(235).At(24, 17).OnDeath(r => r.Spawn(Monster(95).At(28, 13))),
                            Monster(235).At(36, 17))))))
            .OnEnter(r => r.Dialog(6242))
            .OnCleared(r => r
                .OpenDoor(room15ToRoom14, room15ToRoom16)
                .AddTime(TimeSpan.FromSeconds(160))
                .Dialog(6243));

        room15.Spawn(Item(1042).At(36, 20));

        room16.Spawn(
            Monster(154).At(27, 20),
            Monster(154).At(26, 15),
            Monster(154).At(27, 22).Bonus());

        room17.Spawn(
            Monster(154).At(19, 24).OnDeath(r => r.Spawn(Monster(154).At(12, 18).OnDeath(r => r.Spawn(
                            Monster(154).At(13, 21),
                            Monster(154).At(35, 22))))),
            Monster(154).At(21, 12).Bonus(),
            Monster(154).At(36, 18));

        room18.OnEnter(r => r.Dialog(6244))
            .OnCleared(r => r
                .OpenDoor(room18ToRoom19, room18ToRoom17)
                .Dialog(6245));
        room18Lever1.OnUse(r => r.Spawn(
            Monster(76).At(36, 17),
            Monster(76).At(34, 24),
            Monster(76).At(26, 22).OnDeath(r => r.Spawn(Monster(232).At(22, 14))),
            Monster(76).At(25, 19).OnDeath(r => r.Spawn(Monster(232).At(28, 25).OnDeath(r => r.Spawn(Monster(244).At(25, 17).OnDeath(r => r.Spawn(Monster(244).At(17, 24))))))),
            Monster(76).At(25, 13).OnDeath(r => r.Spawn(Monster(244).At(29, 14))),
            Monster(76).At(24, 22),
            Monster(76).At(22, 25).Bonus().OnDeath(r => r.Spawn(
                    Monster(244).At(32, 14),
                    Monster(232).At(16, 13))),
            Monster(76).At(13, 18)));

        room18.Spawn(Item(1042).At(13, 20));

        room19.Spawn(
            Monster(154).At(37, 21),
            Monster(154).At(35, 25).Bonus(),
            Monster(154).At(35, 21));

        room20.Spawn(
            Monster(154).At(32, 25).Bonus(),
            Monster(154).At(30, 26),
            Monster(154).At(13, 16),
            Monster(154).At(16, 23),
            Monster(154).At(6, 19));
    }
}

return new TimeSpace48();
