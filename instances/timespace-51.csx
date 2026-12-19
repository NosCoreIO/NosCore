public class TimeSpace51 : TimeSpaceScript
{
    public TimeSpace51() : base(51, "Kenel contre Catlotte")
    {
        Levels(58, 99);
        Start(14, 13);
        Requires(1012, 5);
        Lives(2);
        Clock(TimeSpan.FromSeconds(240));
        Special(1014, 99);
        Reward(2003, 4);
        Reward(1087, 1);

        var room1 = Room(4814, 0, 6);
        var room2 = Room(4809, 1, 6);
        var room3 = Room(4802, 1, 7);
        var room4 = Room(4805, 2, 7);
        var room5 = Room(4816, 3, 7);
        var room6 = Room(4807, 1, 8);
        var room7 = Room(4811, 1, 9);
        var room8 = Room(4810, 2, 9);
        var room9 = Room(4812, 2, 8);
        var room10 = Room(4809, 3, 8);
        var room11 = Room(4811, 3, 9);
        var room12 = Room(4810, 4, 9);
        var room13 = Room(4807, 4, 8);
        var room14 = Room(4807, 4, 7);
        var room15 = Room(4809, 4, 6);
        var room16 = Room(4806, 3, 6);
        var room17 = Room(4811, 2, 6);

        room1.Portal(new(29, 14), room2, new(1, 14), locked: false);
        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.Portal(new(15, 28), room3, new(15, 0), locked: false);
        room2.Portal(new(1, 14), room1, new(29, 14), locked: false);

        room3.Portal(new(15, 0), room2, new(15, 28), locked: false);
        room3.Portal(new(29, 14), room4, new(1, 14), locked: false);
        var room3ToRoom6 = room3.Portal(new(15, 28), room6, new(15, 0));

        room4.Portal(new(28, 14), room5, new(1, 14), locked: false);
        room4.Portal(new(1, 14), room3, new(29, 14), locked: false);

        var room5ToRoom4 = room5.Portal(new(1, 14), room4, new(28, 14));

        var room6ToRoom3 = room6.Portal(new(15, 0), room3, new(15, 28));
        var room6ToRoom7 = room6.Portal(new(15, 28), room7, new(15, 0));

        room7.Portal(new(15, 0), room6, new(15, 28), locked: false);
        room7.Portal(new(29, 14), room8, new(1, 14), locked: false);

        room8.Portal(new(15, 0), room9, new(15, 28), locked: false);
        room8.Portal(new(1, 14), room7, new(29, 14), locked: false);

        room9.Portal(new(29, 14), room10, new(1, 14), locked: false);
        room9.Portal(new(15, 28), room8, new(15, 0), locked: false);

        var room10ToRoom11 = room10.Portal(new(15, 28), room11, new(15, 0));
        room10.Portal(new(1, 14), room9, new(29, 14));

        room11.Portal(new(15, 0), room10, new(15, 28), locked: false);
        room11.Portal(new(29, 14), room12, new(1, 14), locked: false);

        room12.Portal(new(15, 0), room13, new(15, 28), locked: false);
        room12.Portal(new(1, 14), room11, new(29, 14), locked: false);

        var room13ToRoom14 = room13.Portal(new(15, 0), room14, new(15, 28));
        var room13ToRoom12 = room13.Portal(new(15, 28), room12, new(15, 0));

        var room14ToRoom15 = room14.Portal(new(15, 0), room15, new(15, 28));
        var room14ToRoom13 = room14.Portal(new(15, 28), room13, new(15, 0));

        room15.Portal(new(15, 28), room14, new(15, 0), locked: false);
        room15.Portal(new(1, 14), room16, new(29, 14), locked: false);

        room16.Portal(new(29, 14), room15, new(1, 14), locked: false);
        room16.Portal(new(1, 14), room17, new(29, 14), locked: false);

        var room17Exit = room17.Exit(new(15, 0));
        room17.Portal(new(29, 14), room16, new(1, 14));

        room2.Spawn(Npc(315).At(10, 13))
            .OnEnter(r => r.Dialog(6253));

        room3.Spawn(
            Monster(235).At(21, 17).OnDeath(r => r.Spawn(Monster(241).At(17, 8))),
            Monster(244).At(18, 15).Bonus().OnDeath(r => r.Spawn(
                    Monster(244).At(16, 15),
                    Monster(235).At(21, 18))),
            Monster(235).At(15, 20));

        room4.Spawn(
            Monster(235).At(22, 16).Bonus(),
            Monster(244).At(20, 17).OnDeath(r => r.Spawn(Monster(241).At(17, 8))),
            Monster(235).At(14, 22).OnDeath(r => r.Spawn(
                    Monster(244).At(16, 15),
                    Monster(235).At(21, 18))));

        room5.Spawn(
            Monster(244).At(20, 11),
            Monster(241).At(13, 18).OnDeath(r => r.Spawn(Monster(241).At(20, 17).OnDeath(r => r.Spawn(
                            Monster(218).At(16, 9),
                            Monster(218).At(19, 14),
                            Monster(218).At(12, 10))))),
            Monster(241).At(8, 13).Bonus().OnDeath(r => r.Spawn(Monster(244).At(15, 15))))
            .Spawn(Npc(323).At(5, 14).Ally())
            .OnCleared(r => r
            .OpenDoor(room5ToRoom4, room3ToRoom6)
            .Dialog(6254));

        room6.Spawn(
            Monster(244).At(20, 11).OnDeath(r => r.Spawn(
                    Monster(218).At(16, 9),
                    Monster(218).At(19, 14))),
            Monster(241).At(13, 18),
            Monster(241).At(10, 12).Bonus().OnDeath(r => r.Spawn(Monster(244).At(11, 15).OnDeath(r => r.Spawn(Monster(241).At(20, 17).OnDeath(r => r.Spawn(Monster(218).At(12, 10))))))))
            .Spawn(Npc(122).At(19, 9).Ally(), Npc(315).At(14, 7).Ally(), Npc(122).At(14, 5).Ally(), Npc(122).At(11, 6).Ally())
            .OnCleared(r => r
            .OpenDoor(room6ToRoom3, room6ToRoom7)
            .AddTime(TimeSpan.FromSeconds(300))
            .Dialog(6255));

        room8.Spawn(
            Monster(235).At(19, 17),
            Monster(244).At(19, 18),
            Monster(235).At(12, 21).Bonus().OnDeath(r => r.Spawn(
                    Monster(244).At(16, 15).OnDeath(r => r.Spawn(Monster(241).At(17, 8))),
                    Monster(235).At(21, 18))));

        room9.Spawn(
            Monster(235).At(19, 15).OnDeath(r => r.Spawn(Monster(241).At(17, 8))),
            Monster(244).At(21, 8),
            Monster(235).At(19, 23).Bonus().OnDeath(r => r.Spawn(
                    Monster(244).At(16, 15),
                    Monster(235).At(21, 18))));

        room10.Spawn(
            Monster(244).At(20, 11).OnDeath(r => r.Spawn(Monster(218).At(12, 10))),
            Monster(241).At(11, 17).OnDeath(r => r.Spawn(Monster(241).At(20, 17).OnDeath(r => r.Spawn(
                            Monster(218).At(16, 9),
                            Monster(218).At(19, 14))))),
            Monster(241).At(7, 13).Bonus().OnDeath(r => r.Spawn(Monster(244).At(13, 15))))
            .Spawn(Npc(323).At(8, 14).Ally())
            .OnCleared(r => r
            .OpenDoor(room10ToRoom11)
            .Dialog(6256));

        room12.Spawn(
            Monster(235).At(12, 22).Bonus().OnDeath(r => r.Spawn(
                    Monster(244).At(16, 15),
                    Monster(235).At(21, 18))),
            Monster(244).At(22, 13),
            Monster(235).At(18, 22).OnDeath(r => r.Spawn(Monster(241).At(17, 8))));

        room13.Spawn(
            Monster(244).At(20, 11).Bonus(),
            Monster(241).At(13, 18).OnDeath(r => r.Spawn(
                    Monster(244).At(13, 15).OnDeath(r => r.Spawn(Monster(218).At(12, 10))),
                    Monster(241).At(20, 17).OnDeath(r => r.Spawn(
                            Monster(218).At(16, 9),
                            Monster(218).At(19, 14))))),
            Monster(241).At(10, 12))
            .Spawn(Npc(122).At(17, 21).Ally(), Npc(122).At(15, 20).Ally(), Npc(329).At(14, 22).Ally(), Npc(122).At(11, 21).Ally())
            .OnCleared(r => r
            .OpenDoor(room13ToRoom12, room13ToRoom14)
            .AddTime(TimeSpan.FromSeconds(200))
            .Dialog(6257));

        room14.Spawn(
            Monster(244).At(20, 11),
            Monster(241).At(13, 18).Bonus().OnDeath(r => r.Spawn(Monster(244).At(13, 15).OnDeath(r => r.Spawn(Monster(241).At(20, 17).OnDeath(r => r.Spawn(
                                    Monster(218).At(16, 9),
                                    Monster(218).At(19, 14))))))),
            Monster(241).At(10, 12).OnDeath(r => r.Spawn(Monster(218).At(12, 10))))
            .Spawn(Npc(323).At(15, 21).Ally())
            .OnCleared(r => r
            .OpenDoor(room14ToRoom15, room14ToRoom13)
            .Dialog(6258));

        room16.Spawn(
            Monster(235).At(12, 13),
            Monster(244).At(23, 12).OnDeath(r => r.Spawn(
                    Monster(244).At(16, 15),
                    Monster(235).At(21, 18).OnDeath(r => r.Spawn(Monster(241).At(17, 8))))),
            Monster(235).At(16, 20).Bonus());

        room17.OnEnter(r => r.Dialog(6259))
            .OnDialogClosed(6259, r => r.Spawn(Monster(329).At(14, 16).Bonus()))
            .OnCleared(r => r
            .OpenDoor(room17Exit)
            .Dialog(6260));
    }
}

return new TimeSpace51();
