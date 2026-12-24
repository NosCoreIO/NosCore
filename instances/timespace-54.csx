public class TimeSpace54 : TimeSpaceScript
{
    public TimeSpace54() : base(54, LanguageKey.TIMESPACE_54_TITLE)
    {
        Levels(60, 99);
        MonsterLevel(315, 60);
        Start(7, 13);
        Requires(1012, 6);
        Lives(3);
        Clock(TimeSpan.FromSeconds(300));
        Draw(720, 1);
        Special(1027, 99);
        Reward(2003, 4);
        Reward(1087, 1);
        Reputation(600);

        var room1 = Room(4814, 0, 7);
        var room2 = Room(4809, 1, 7);
        var room3 = Room(4802, 1, 8);
        var room4 = Room(4808, 1, 9);
        var room5 = Room(4806, 2, 8);
        var room6 = Room(4811, 1, 10);
        var room7 = Room(4810, 2, 10);
        var room8 = Room(4812, 2, 9);
        var room9 = Room(4800, 3, 9);
        var room10 = Room(4811, 3, 10);
        var room11 = Room(4810, 4, 10);
        var room12 = Room(4804, 4, 9);
        var room13 = Room(4809, 3, 8);
        var room14 = Room(4808, 4, 8);
        var room15 = Room(4809, 4, 7);
        var room16 = Room(4805, 3, 7);
        var room17 = Room(4811, 2, 7);

        room1.Portal(new(29, 14), room2, new(1, 14), locked: false);
        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        var room2ToRoom3 = room2.Portal(new(15, 28), room3, new(15, 0));
        var room2ToRoom1 = room2.Portal(new(1, 14), room1, new(29, 14));

        room3.Portal(new(15, 0), room2, new(15, 28), locked: false);
        room3.Portal(new(29, 14), room5, new(1, 14), locked: false);
        room3.Portal(new(15, 28), room4, new(15, 0), locked: false);

        var room4ToRoom3 = room4.Portal(new(15, 0), room3, new(15, 28));
        var room4ToRoom6 = room4.Portal(new(15, 28), room6, new(15, 0));

        room5.Portal(new(29, 14), room13, new(1, 14));
        room5.Portal(new(1, 14), room3, new(29, 14), locked: false);

        room6.Portal(new(15, 0), room4, new(15, 28), locked: false);
        room6.Portal(new(29, 14), room7, new(1, 14), locked: false);

        room7.Portal(new(15, 0), room8, new(15, 28), locked: false);
        room7.Portal(new(1, 14), room6, new(29, 14), locked: false);

        room8.Portal(new(29, 14), room9, new(1, 14), locked: false);
        room8.Portal(new(15, 28), room7, new(15, 0), locked: false);

        var room9ToRoom13 = room9.Portal(new(15, 1), room13, new(15, 28));
        var room9ToRoom12 = room9.Portal(new(28, 14), room12, new(1, 14));
        var room9ToRoom10 = room9.Portal(new(15, 28), room10, new(15, 0));
        var room9ToRoom8 = room9.Portal(new(1, 14), room8, new(29, 14));

        room10.Portal(new(15, 0), room9, new(15, 28), locked: false);
        room10.Portal(new(29, 14), room11, new(1, 14), locked: false);

        room11.Portal(new(15, 0), room12, new(15, 28), locked: false);
        room11.Portal(new(1, 14), room10, new(29, 14), locked: false);

        room12.Portal(new(15, 0), room14, new(15, 28), locked: false);
        room12.Portal(new(15, 28), room11, new(15, 0), locked: false);
        room12.Portal(new(1, 14), room9, new(28, 14), locked: false);

        room13.Portal(new(15, 28), room9, new(15, 1));
        room13.Portal(new(1, 14), room5, new(29, 14), locked: false);

        room14.Portal(new(15, 0), room15, new(15, 28), locked: false);
        room14.Portal(new(15, 28), room12, new(15, 0), locked: false);

        room15.Portal(new(15, 28), room14, new(15, 0), locked: false);
        room15.Portal(new(1, 14), room16, new(28, 14), locked: false);

        room16.Portal(new(28, 14), room15, new(1, 14), locked: false);
        room16.Portal(new(1, 14), room17, new(29, 14), locked: false);

        var room17Exit = room17.Exit(new(15, 0));
        var room17ToRoom16 = room17.Portal(new(29, 14), room16, new(1, 14));

        IRoom Ambush(IRoom room, int dialog, params IMonster[] monsters) => room
            .OnEnter(r => r.Dialog(dialog))
            .OnDialogClosed(dialog, r => r.Spawn(monsters))
            .OnKills(2, r => r.Spawn(Monster(122).At(17, 16)))
            .OnKills(4, r => r.Spawn(Monster(122).At(17, 10)))
            .OnKills(5, r => r.Spawn(Monster(122).At(14, 7)));

        Ambush(room2, 6270, Monster(119).At(21, 19), Monster(119).At(19, 12), Monster(116).At(17, 14),
                Monster(119).At(16, 7), Monster(116).At(14, 9), Monster(315).At(14, 12).Bonus())
            .OnCleared(r => r
                .OpenDoor(room2ToRoom1, room2ToRoom3)
                .Say(LanguageKey.TIMESPACE_KENEL_WITHDREW));

        Ambush(room4, 6271, Monster(119).At(21, 19), Monster(119).At(19, 12), Monster(116).At(17, 14).Bonus(),
                Monster(119).At(16, 7), Monster(116).At(14, 9), Monster(315).At(14, 12))
            .OnCleared(r => r
                .OpenDoor(room4ToRoom3, room4ToRoom6)
                .AddTime(TimeSpan.FromSeconds(200))
                .Say(LanguageKey.TIMESPACE_KENEL_DISAPPEARED));

        Ambush(room9, 6272, Monster(119).At(21, 19), Monster(119).At(19, 12), Monster(116).At(17, 14).Bonus(),
                Monster(119).At(16, 7), Monster(116).At(14, 9), Monster(315).At(14, 12))
            .OnCleared(r => r
                .OpenDoor(room9ToRoom13, room9ToRoom8, room9ToRoom12, room9ToRoom10)
                .AddTime(TimeSpan.FromSeconds(200))
                .Say(LanguageKey.TIMESPACE_KENEL_DISAPPEARED));

        room13.OnEnter(r => r.Say(LanguageKey.TIMESPACE_DANGEROUS_PLACE_WE_ARE_LOST))
            .Spawn(Monster(245).At(13, 18), Monster(236).At(14, 17), Monster(236).At(11, 19), Monster(236).At(5, 12).Bonus(),
                Monster(236).At(5, 12), Monster(245).At(8, 10))
            .OnKills(1, r => r.Spawn(Monster(236).At(15, 15)))
            .OnKills(2, r => r.Spawn(Monster(236).At(14, 13)))
            .OnKills(3, r => r.Spawn(Monster(236).At(19, 11)))
            .OnKills(4, r => r.Spawn(Monster(236).At(15, 19), Monster(236).At(18, 15)));

        room14.OnEnter(r => r
            .Say(LanguageKey.TIMESPACE_MYSTERIOUS_CATSY_APPEARS)
            .Dialog(6273));

        room17.Spawn(Npc(247).At(19, 15).Ally(), Npc(247).At(19, 10).Ally(), Npc(335).At(18, 13).Ally())
            .OnEnter(r => r.Dialog(6274))
            .OnDialogClosed(6274, r => r.Spawn(
                Monster(116).At(22, 10).Bonus(), Monster(116).At(18, 20), Monster(119).At(13, 10), Monster(315).At(14, 12)))
            .OnKills(1, r => r.Spawn(Monster(116).At(19, 6)))
            .OnKills(2, r => r.Spawn(Monster(116).At(21, 14), Monster(116).At(21, 18)))
            .OnKills(4, r => r.Spawn(Monster(122).At(12, 20)))
            .OnKills(5, r => r.Spawn(Monster(122).At(17, 17)))
            .OnKills(7, r => r.Spawn(Monster(122).At(12, 7)))
            .OnCleared(r => r
                .OpenDoor(room17Exit)
                .OpenDoor(room17ToRoom16)
                .Dialog(6275));
    }
}

return new TimeSpace54();
