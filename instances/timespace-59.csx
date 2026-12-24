public class TimeSpace59 : TimeSpaceScript
{
    public TimeSpace59() : base(59, LanguageKey.TIMESPACE_59_TITLE)
    {
        Levels(64, 99);
        Start(15, 7);
        Requires(1012, 6);
        Lives(2);
        ProtectNpc();
        Clock(TimeSpan.FromSeconds(300));
        Special(2048, 30);
        Reward(1032, 1);
        Reward(1087, 1);
        Reputation(640);

        var room1 = Room(4800, 0, 4);
        var room2 = Room(2100, 0, 5);
        var room3 = Room(4807, 0, 6);
        var room4 = Room(4807, 0, 7);
        var room5 = Room(4807, 0, 8);
        var room6 = Room(4811, 0, 9);
        var room7 = Room(4805, 1, 9);
        var room8 = Room(4805, 2, 9);
        var room9 = Room(4805, 3, 9);
        var room10 = Room(4805, 4, 9);
        var room11 = Room(4805, 5, 9);
        var room12 = Room(4805, 6, 9);
        var room13 = Room(4805, 7, 9);
        var room14 = Room(4805, 8, 9);
        var room15 = Room(4810, 9, 9);
        var room16 = Room(4807, 9, 8);
        var room17 = Room(4807, 9, 7);
        var room18 = Room(4807, 9, 6);

        room1.Portal(new(15, 28), room2, new(34, 11), locked: false);
        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        var room2ToRoom1 = room2.Portal(new(34, 11), room1, new(15, 28));
        var room2ToRoom3 = room2.Portal(new(32, 59), room3, new(15, 0));

        room3.Portal(new(15, 0), room2, new(32, 59), locked: false);
        room3.Portal(new(15, 28), room4, new(15, 0), locked: false);

        room4.Portal(new(15, 0), room3, new(15, 28));
        var room4ToRoom5 = room4.Portal(new(15, 28), room5, new(15, 0));

        room5.Portal(new(15, 0), room4, new(15, 28), locked: false);
        room5.Portal(new(15, 28), room6, new(15, 0), locked: false);

        room6.Portal(new(15, 0), room5, new(15, 28));
        var room6ToRoom7 = room6.Portal(new(29, 14), room7, new(1, 14));

        room7.Portal(new(28, 14), room8, new(1, 14), locked: false);
        room7.Portal(new(1, 14), room6, new(29, 14), locked: false);

        room8.Portal(new(28, 14), room9, new(1, 14), locked: false);
        room8.Portal(new(1, 14), room7, new(28, 14), locked: false);

        var room9ToRoom10 = room9.Portal(new(28, 14), room10, new(1, 14));
        room9.Portal(new(1, 14), room8, new(28, 14));

        room10.Portal(new(28, 14), room11, new(1, 14), locked: false);
        room10.Portal(new(1, 14), room9, new(28, 14), locked: false);

        var room11ToRoom12 = room11.Portal(new(28, 14), room12, new(1, 14));
        room11.Portal(new(1, 14), room10, new(28, 14));

        var room12ToRoom13 = room12.Portal(new(28, 14), room13, new(1, 14));
        room12.Portal(new(1, 14), room11, new(28, 14));

        room13.Portal(new(28, 14), room14, new(1, 14), locked: false);
        room13.Portal(new(1, 14), room12, new(28, 14), locked: false);

        room14.Portal(new(28, 14), room15, new(1, 14), locked: false);
        room14.Portal(new(1, 14), room13, new(28, 14), locked: false);

        var room15ToRoom16 = room15.Portal(new(15, 0), room16, new(15, 28));
        room15.Portal(new(1, 14), room14, new(28, 14));

        room16.Portal(new(15, 0), room17, new(15, 28), locked: false);
        room16.Portal(new(15, 28), room15, new(15, 0), locked: false);

        var room17ToRoom18 = room17.Portal(new(15, 0), room18, new(15, 28));
        room17.Portal(new(15, 28), room16, new(15, 0));

        room18.Portal(new(15, 28), room17, new(15, 0), locked: false);
        room18.Exit(new(15, 0), locked: false);
        room18.OnEnter(r => r.Dialog(6298));

        room2.Spawn(
            Monster(122).At(44, 27),
            Monster(122).At(41, 27),
            Monster(122).At(35, 27),
            Monster(122).At(29, 27),
            Monster(122).At(25, 27).Bonus(),
            Monster(122).At(17, 27),
            Monster(315).At(34, 41))
            .Spawn(Npc(326).At(34, 16).Escort(), Npc(335).At(31, 16).Escort())
            .OnEnter(r => r.Dialog(6296))
            .OnCleared(r => r
                .OpenDoor(room2ToRoom1, room2ToRoom3)
                .AddTime(TimeSpan.FromSeconds(120))
                .Dialog(6297));
        room2.OnKills(1, r => r.Spawn(Monster(122).At(48, 27)))
            .OnKills(2, r => r.Spawn(Monster(122).At(54, 27)))
            .OnKills(3, r => r.Spawn(Monster(122).At(25, 34)))
            .OnKills(4, r => r.Spawn(Monster(122).At(31, 33)))
            .OnKills(5, r => r.Spawn(Monster(122).At(44, 34)))
            .OnKills(6, r => r.Spawn(Monster(122).At(50, 35)))
            .OnKills(7, r => r.Spawn(Monster(122).At(11, 43), Monster(122).At(15, 37)))
            .OnKills(8, r => r.Spawn(Monster(122).At(52, 39)))
            .OnKills(9, r => r.Spawn(Monster(122).At(56, 47)))
            .OnKills(10, r => r.Spawn(Monster(122).At(25, 20), Monster(122).At(30, 21)))
            .OnKills(12, r => r.Spawn(Monster(122).At(35, 21), Monster(122).At(40, 21), Monster(122).At(45, 20)));

        room3.Spawn(Npc(315).At(10, 12).Escort());

        room4.Spawn(
            Monster(240).At(21, 10),
            Monster(240).At(18, 10),
            Monster(228).At(15, 17),
            Monster(243).At(14, 20),
            Monster(240).At(14, 10).Bonus(),
            Monster(243).At(11, 20),
            Monster(240).At(10, 10))
            .OnCleared(r => r
                .OpenDoor(room4ToRoom5)
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED)
                .AddTime(TimeSpan.FromSeconds(100)));
        room4.OnKills(1, r => r.Spawn(Monster(243).At(19, 21)))
            .OnKills(3, r => r.Spawn(Monster(265).At(9, 15)))
            .OnKills(5, r => r.Spawn(Monster(265).At(21, 15)));

        room6.Spawn(
            Monster(205).At(22, 15).Bonus(),
            Monster(205).At(21, 9),
            Monster(240).At(19, 13),
            Monster(240).At(18, 11),
            Monster(240).At(17, 13),
            Monster(240).At(16, 11),
            Monster(205).At(13, 7))
            .OnCleared(r => r
                .OpenDoor(room6ToRoom7)
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED)
                .AddTime(TimeSpan.FromSeconds(100)));
        room6.OnKills(3, r => r.Spawn(Monster(243).At(14, 14), Monster(243).At(17, 18)))
            .OnKills(5, r => r.Spawn(Monster(243).At(11, 11)))
            .OnKills(7, r => r.Spawn(Monster(246).At(11, 15), Monster(246).At(13, 18)));

        room9.Spawn(
            Monster(235).At(19, 19),
            Monster(235).At(21, 9),
            Monster(246).At(18, 15),
            Monster(246).At(18, 11),
            Monster(235).At(17, 20).Bonus(),
            Monster(235).At(16, 8),
            Monster(238).At(15, 20),
            Monster(238).At(15, 17),
            Monster(238).At(15, 15),
            Monster(238).At(15, 13),
            Monster(238).At(15, 10),
            Monster(235).At(13, 20),
            Monster(235).At(13, 8),
            Monster(235).At(11, 8),
            Monster(235).At(10, 20))
            .OnCleared(r => r
                .OpenDoor(room9ToRoom10)
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED)
                .AddTime(TimeSpan.FromSeconds(90)));

        room11.Spawn(
            Monster(240).At(21, 10),
            Monster(240).At(18, 10),
            Monster(228).At(15, 17),
            Monster(243).At(14, 20),
            Monster(240).At(14, 10),
            Monster(243).At(13, 18).Bonus(),
            Monster(240).At(10, 10))
            .OnCleared(r => r
                .OpenDoor(room11ToRoom12)
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED)
                .AddTime(TimeSpan.FromSeconds(90)));
        room11.OnKills(1, r => r.Spawn(Monster(243).At(19, 21)));

        room12.Spawn(
            Monster(205).At(22, 15),
            Monster(205).At(21, 9).Bonus(),
            Monster(240).At(19, 13),
            Monster(240).At(18, 11),
            Monster(240).At(17, 13),
            Monster(240).At(16, 11),
            Monster(205).At(15, 9),
            Monster(243).At(17, 18))
            .OnCleared(r => r
                .OpenDoor(room12ToRoom13)
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED)
                .AddTime(TimeSpan.FromSeconds(80)));
        room12.OnKills(3, r => r.Spawn(Monster(243).At(14, 14)))
            .OnKills(5, r => r.Spawn(Monster(243).At(11, 11)))
            .OnKills(7, r => r.Spawn(Monster(246).At(11, 15), Monster(246).At(13, 18)));

        room15.Spawn(
            Monster(240).At(21, 10),
            Monster(240).At(18, 10).Bonus(),
            Monster(228).At(15, 17),
            Monster(243).At(16, 19),
            Monster(240).At(14, 10),
            Monster(243).At(11, 20),
            Monster(240).At(10, 10),
            Monster(265).At(9, 15))
            .OnCleared(r => r
                .OpenDoor(room15ToRoom16)
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED)
                .AddTime(TimeSpan.FromSeconds(80)));
        room15.OnKills(1, r => r.Spawn(Monster(243).At(19, 21)))
            .OnKills(4, r => r.Spawn(Monster(231).At(9, 15)))
            .OnKills(5, r => r.Spawn(Monster(265).At(21, 15)));

        room17.Spawn(
            Monster(243).At(21, 9),
            Monster(258).At(15, 18),
            Monster(258).At(15, 17).Bonus(),
            Monster(258).At(15, 16),
            Monster(258).At(14, 18),
            Monster(258).At(14, 17),
            Monster(258).At(14, 16),
            Monster(243).At(13, 8),
            Monster(243).At(12, 17),
            Monster(243).At(7, 7))
            .OnCleared(r => r
                .OpenDoor(room17ToRoom18)
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED)
                .AddTime(TimeSpan.FromSeconds(70)));
        room17.OnKills(1, r => r.Spawn(Monster(243).At(9, 9)))
            .OnKills(2, r => r.Spawn(Monster(243).At(18, 8), Monster(243).At(22, 9)))
            .OnKills(3, r => r.Spawn(Monster(243).At(19, 16)));
    }
}

return new TimeSpace59();
