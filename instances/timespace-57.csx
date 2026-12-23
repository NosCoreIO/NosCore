public class TimeSpace57 : TimeSpaceScript
{
    public TimeSpace57() : base(57, LanguageKey.TIMESPACE_57_TITLE)
    {
        Levels(62, 99);
        Start(12, 9);
        Requires(1012, 6);
        Lives(3);
        Clock(TimeSpan.FromSeconds(600));
        ProtectNpc();
        Special(1011, 50);
        Reward(1033, 1);
        Reward(1087, 1);
        Reputation(620);

        var room1 = Room(4814, 0, 5);
        var room2 = Room(4809, 1, 5);
        var room3 = Room(4802, 1, 6);
        var room4 = Room(4800, 2, 6);
        var room5 = Room(4815, 2, 5);
        var room6 = Room(4803, 3, 6);
        var room7 = Room(4812, 3, 5);
        var room8 = Room(4816, 4, 5);
        var room9 = Room(4816, 4, 6);
        var room10 = Room(4802, 2, 7);
        var room11 = Room(4803, 2, 8);
        var room12 = Room(4812, 1, 8);
        var room13 = Room(4813, 1, 7);
        var room14 = Room(4805, 3, 7);
        var room15 = Room(4801, 4, 7);
        var room16 = Room(4805, 5, 7);
        var room17 = Room(4809, 6, 7);
        var room18 = Room(4810, 4, 8);
        var room19 = Room(4805, 3, 8);
        var room20 = Room(4811, 1, 9);
        var room21 = Room(4806, 2, 9);
        var room22 = Room(4805, 3, 9);
        var room23 = Room(4805, 4, 9);
        var room24 = Room(4803, 5, 9);
        var room25 = Room(4812, 5, 8);
        var room26 = Room(4810, 6, 8);
        var room27 = Room(4805, 6, 9);
        var room28 = Room(4805, 7, 9);
        var room29 = Room(4803, 8, 9);
        var room30 = Room(4809, 8, 8);
        var room31 = Room(4814, 7, 8);
        var room32 = Room(4803, 9, 9);
        var room33 = Room(4807, 9, 8);
        var room34 = Room(4804, 9, 7);
        var room35 = Room(4814, 8, 7);
        var room36 = Room(4809, 9, 6);
        var room37 = Room(4814, 8, 6);
        var room38 = Room(4810, 10, 9);
        var room39 = Room(4807, 10, 8);
        var room40 = Room(4807, 10, 7);
        var room41 = Room(4807, 10, 6);
        var room42 = Room(4809, 10, 5);
        var room43 = Room(4803, 9, 5);
        var room44 = Room(4814, 8, 5);
        var room45 = Room(4809, 9, 4);
        var room46 = Room(4811, 8, 4);
        var room47 = Room(4812, 8, 3);
        var room48 = Room(4805, 9, 3);

        room1.Portal(new(29, 14), room2, new(1, 14), locked: false);

        room2.Portal(new(15, 28), room3, new(15, 0), locked: false);
        room2.Portal(new(1, 14), room1, new(29, 14), locked: false);

        room3.Portal(new(15, 0), room2, new(15, 28), locked: false);
        room3.Portal(new(29, 14), room4, new(1, 14), locked: false);
        room3.Portal(new(15, 28), room13, new(15, 0), locked: false);

        room4.Portal(new(15, 1), room5, new(15, 28), locked: false);
        room4.Portal(new(28, 14), room6, new(1, 14), locked: false);
        room4.Portal(new(15, 28), room10, new(15, 0), locked: false);
        room4.Portal(new(1, 14), room3, new(29, 14), locked: false);

        var room5ToRoom4 = room5.Portal(new(15, 28), room4, new(15, 1));

        room6.Portal(new(15, 0), room7, new(15, 28), locked: false);
        room6.Portal(new(28, 14), room9, new(1, 14), locked: false);
        room6.Portal(new(1, 14), room4, new(28, 14), locked: false);

        room7.Portal(new(29, 14), room8, new(1, 14), locked: false);
        room7.Portal(new(15, 28), room6, new(15, 0), locked: false);

        var room8ToRoom7 = room8.Portal(new(1, 14), room7, new(29, 14));

        var room9ToRoom6 = room9.Portal(new(1, 14), room6, new(28, 14));

        room10.Portal(new(15, 0), room4, new(15, 28), locked: false);
        room10.Portal(new(29, 14), room14, new(1, 14), locked: false);
        room10.Portal(new(15, 28), room11, new(15, 0), locked: false);

        room11.Portal(new(15, 0), room10, new(15, 28), locked: false);
        room11.Portal(new(28, 14), room19, new(1, 14), locked: false);
        room11.Portal(new(1, 14), room12, new(29, 14), locked: false);

        room12.Portal(new(29, 14), room11, new(1, 14), locked: false);
        room12.Portal(new(15, 28), room20, new(15, 0), locked: false);

        var room13ToRoom3 = room13.Portal(new(15, 0), room3, new(15, 28));

        room14.Portal(new(28, 14), room15, new(1, 14), locked: false);
        room14.Portal(new(1, 14), room10, new(29, 14), locked: false);

        room15.Portal(new(29, 14), room16, new(1, 14), locked: false);
        room15.Portal(new(15, 28), room18, new(15, 0), locked: false);
        room15.Portal(new(1, 14), room14, new(28, 14), locked: false);

        room16.Portal(new(28, 14), room17, new(1, 14), locked: false);
        room16.Portal(new(1, 14), room15, new(29, 14), locked: false);

        room17.Portal(new(15, 28), room26, new(15, 0), locked: false);
        room17.Portal(new(1, 14), room16, new(28, 14), locked: false);

        var room18ToRoom15 = room18.Portal(new(15, 0), room15, new(15, 28));
        var room18ToRoom19 = room18.Portal(new(1, 14), room19, new(28, 14));

        var room19ToRoom18 = room19.Portal(new(28, 14), room18, new(1, 14));
        var room19ToRoom11 = room19.Portal(new(1, 14), room11, new(28, 14));

        room20.Portal(new(15, 0), room12, new(15, 28), locked: false);
        room20.Portal(new(29, 14), room21, new(1, 14), locked: false);

        room21.Portal(new(29, 14), room22, new(1, 14), locked: false);
        room21.Portal(new(1, 14), room20, new(29, 14), locked: false);

        room22.Portal(new(28, 14), room23, new(1, 14), locked: false);
        room22.Portal(new(1, 14), room21, new(29, 14), locked: false);

        room23.Portal(new(28, 14), room24, new(1, 14), locked: false);
        room23.Portal(new(1, 14), room22, new(28, 14), locked: false);

        room24.Portal(new(15, 0), room25, new(15, 28), locked: false);
        room24.Portal(new(28, 14), room27, new(1, 14), locked: false);
        room24.Portal(new(1, 14), room23, new(28, 14), locked: false);

        var room25ToRoom26 = room25.Portal(new(29, 14), room26, new(1, 14));
        room25.Portal(new(15, 28), room24, new(15, 0));

        room26.Portal(new(15, 0), room17, new(15, 28), locked: false);
        room26.Portal(new(1, 14), room25, new(29, 14), locked: false);

        room27.Portal(new(28, 14), room28, new(1, 14), locked: false);
        room27.Portal(new(1, 14), room24, new(28, 14), locked: false);

        room28.Portal(new(28, 14), room29, new(1, 14), locked: false);
        room28.Portal(new(1, 14), room27, new(28, 14), locked: false);

        room29.Portal(new(15, 0), room30, new(15, 28), locked: false);
        room29.Portal(new(28, 14), room32, new(1, 14), locked: false);
        room29.Portal(new(1, 14), room28, new(28, 14), locked: false);

        room30.Portal(new(15, 28), room29, new(15, 0), locked: false);
        room30.Portal(new(1, 14), room31, new(29, 14), locked: false);

        var room31ToRoom30 = room31.Portal(new(29, 14), room30, new(1, 14));

        room32.Portal(new(15, 0), room33, new(15, 28), locked: false);
        room32.Portal(new(28, 14), room38, new(1, 14), locked: false);
        room32.Portal(new(1, 14), room29, new(28, 14), locked: false);

        room33.Portal(new(15, 0), room34, new(15, 28), locked: false);
        var room33ToRoom32 = room33.Portal(new(15, 28), room32, new(15, 0));

        room34.Portal(new(15, 0), room36, new(15, 28), locked: false);
        room34.Portal(new(15, 28), room33, new(15, 0), locked: false);
        room34.Portal(new(1, 14), room35, new(29, 14), locked: false);

        var room35ToRoom34 = room35.Portal(new(29, 14), room34, new(1, 14));

        room36.Portal(new(15, 28), room34, new(15, 0), locked: false);
        room36.Portal(new(1, 14), room37, new(29, 14), locked: false);

        var room37ToRoom36 = room37.Portal(new(29, 14), room36, new(1, 14));

        room38.Portal(new(15, 0), room39, new(15, 28), locked: false);
        room38.Portal(new(1, 14), room32, new(28, 14), locked: false);

        room39.Portal(new(15, 0), room40, new(15, 28), locked: false);
        room39.Portal(new(15, 28), room38, new(15, 0), locked: false);

        var room40ToRoom41 = room40.Portal(new(15, 0), room41, new(15, 28));
        var room40ToRoom39 = room40.Portal(new(15, 28), room39, new(15, 0));

        room41.Portal(new(15, 0), room42, new(15, 28), locked: false);
        room41.Portal(new(15, 28), room40, new(15, 0), locked: false);

        room42.Portal(new(15, 28), room41, new(15, 0), locked: false);
        room42.Portal(new(1, 14), room43, new(28, 14), locked: false);

        var room43ToRoom45 = room43.Portal(new(15, 0), room45, new(15, 28));
        room43.Portal(new(28, 14), room42, new(1, 14), locked: false);
        room43.Portal(new(1, 14), room44, new(29, 14), locked: false);

        var room44ToRoom43 = room44.Portal(new(29, 14), room43, new(1, 14));

        room45.Portal(new(15, 28), room43, new(15, 0), locked: false);
        room45.Portal(new(1, 14), room46, new(29, 14), locked: false);

        room46.Portal(new(15, 0), room47, new(15, 28), locked: false);
        room46.Portal(new(29, 14), room45, new(1, 14), locked: false);

        room47.Portal(new(29, 14), room48, new(1, 14), locked: false);

        room48.Portal(new(1, 14), room47, new(29, 14), locked: false);
        room48.Exit(new(28, 14), locked: false);

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        void Patrol(IRoom room, params IMonster[] monsters) => room.Spawn(monsters)
            .OnKills(1, r => r.Spawn(Monster(242).At(20, 15)))
            .OnKills(2, r => r.Spawn(Monster(236).At(10, 16)));

        void Rocks(IRoom room, params IMonster[] monsters) => room.Spawn(monsters)
            .OnKills(1, r => r.Spawn(Monster(245).At(17, 15)))
            .OnKills(3, r => r.Spawn(Monster(245).At(16, 10)));

        void Skeletons(IRoom room, params IMonster[] monsters) => room.Spawn(monsters)
            .OnKills(1, r => r.Spawn(Monster(216).At(15, 20)))
            .OnKills(3, r => r.Spawn(Monster(216).At(18, 18)))
            .OnKills(5, r => r.Spawn(Monster(216).At(20, 10), Monster(216).At(21, 13)));

        IRoom Trap(IRoom room, short column, params IMonster[] monsters) => room.Spawn(monsters)
            .OnKills(4, r => r.Spawn(
                Monster(242).At(10, 7), Monster(242).At(11, 7), Monster(242).At(12, 10), Monster(225).At(column, 20)))
            .OnKills(5, r => r.Spawn(Monster(225).At(column, 17)))
            .OnKills(7, r => r.Spawn(Monster(225).At(column, 10)))
            .OnKills(10, r => r.Spawn(Monster(225).At(column, 7), Monster(246).At(18, 14)));

        IRoom Guards(IRoom room, params IMonster[] monsters) => room.Spawn(monsters)
            .OnKills(2, r => r.Spawn(Monster(237).At(13, 7), Monster(237).At(14, 11)))
            .OnKills(3, r => r.Spawn(Monster(243).At(17, 16)))
            .OnKills(4, r => r.Spawn(Monster(243).At(17, 10)));

        room2.Spawn(Npc(249).At(16, 15), Npc(247).At(16, 11), Npc(249).At(15, 17), Npc(247).At(14, 10), Npc(335).At(13, 14))
            .OnEnter(r => r.Dialog(6289));

        Patrol(room3, Monster(245).At(19, 11), Monster(236).At(13, 13).Bonus());

        Trap(room5, 15, Monster(242).At(12, 22), Monster(242).At(10, 19), Monster(242).At(10, 15),
                Monster(242).At(12, 11).Bonus(), Monster(242).At(11, 22))
            .OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(150)))
            .OnCleared(r => r
                .OpenDoor(room5ToRoom4)
                .AddTime(TimeSpan.FromSeconds(200))
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED)
                .StopRoomClock());

        Patrol(room7, Monster(245).At(20, 11).Bonus(), Monster(236).At(11, 15));

        Guards(room8, Monster(237).At(14, 16), Monster(237).At(13, 21), Monster(234).At(10, 9), Monster(234).At(9, 19).Bonus())
            .Spawn(Item(1042).At(24, 5), Item(1042).At(22, 14))
            .OnCleared(r => r
                .OpenDoor(room8ToRoom7)
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED));

        Trap(room9, 15, Monster(242).At(12, 22), Monster(242).At(12, 19), Monster(242).At(12, 17),
                Monster(242).At(12, 11), Monster(242).At(11, 23).Bonus())
            .OnCleared(r => r
                .OpenDoor(room9ToRoom6)
                .Say(Game18NConstString.QuickMissionComplete));

        Rocks(room11, Monster(207).At(13, 21).Bonus(), Monster(207).At(14, 13), Monster(207).At(14, 8), Monster(207).At(13, 13));

        Guards(room13, Monster(237).At(14, 16), Monster(237).At(13, 21), Monster(234).At(11, 6).Bonus(), Monster(234).At(8, 18))
            .OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(100)))
            .OnCleared(r => r
                .OpenDoor(room13ToRoom3)
                .AddTime(TimeSpan.FromSeconds(120))
                .Say(LanguageKey.TIMESPACE_ALL_MONSTERS_DEFEATED)
                .StopRoomClock());

        Patrol(room14, Monster(245).At(9, 11).Bonus(), Monster(236).At(12, 23));

        Patrol(room16, Monster(245).At(20, 18).Bonus(), Monster(236).At(6, 7));

        Guards(room18, Monster(234).At(19, 21).Bonus(), Monster(237).At(14, 16), Monster(237).At(13, 21), Monster(234).At(10, 9))
            .Spawn(Item(1042).At(22, 15), Item(1042).At(22, 12))
            .OnCleared(r => r
                .OpenDoor(room18ToRoom15, room18ToRoom19)
                .AddTime(TimeSpan.FromSeconds(100))
                .Say(Game18NConstString.QuickMissionComplete));

        Trap(room19, 15, Monster(242).At(15, 22).Bonus(), Monster(242).At(12, 22), Monster(242).At(12, 19),
                Monster(242).At(12, 17), Monster(242).At(12, 11))
            .OnCleared(r => r
                .OpenDoor(room19ToRoom18, room19ToRoom11)
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED));

        Patrol(room20, Monster(245).At(27, 15), Monster(236).At(12, 7).Bonus());

        Patrol(room22, Monster(245).At(16, 18), Monster(236).At(21, 9).Bonus());

        Rocks(room24, Monster(207).At(18, 22), Monster(207).At(23, 16), Monster(207).At(13, 8).Bonus(), Monster(207).At(21, 11));

        Trap(room25, 18, Monster(242).At(12, 22), Monster(242).At(12, 19), Monster(242).At(12, 17).Bonus(),
                Monster(242).At(12, 11), Monster(242).At(11, 22))
            .OnCleared(r => r
                .OpenDoor(room25ToRoom26)
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED));

        room27.Spawn(Npc(307).At(18, 14), Npc(249).At(16, 15), Npc(247).At(16, 11), Npc(249).At(15, 17), Npc(247).At(13, 10))
            .Spawn(Npc(335).At(13, 14).Escort())
            .OnEnter(r => r.Dialog(6290));

        Rocks(room29, Monster(207).At(5, 12).Bonus(), Monster(207).At(14, 17), Monster(207).At(5, 5), Monster(207).At(16, 19));

        Guards(room31, Monster(237).At(14, 16), Monster(237).At(13, 21), Monster(234).At(10, 9), Monster(234).At(9, 19).Bonus())
            .Spawn(Item(1042).At(5, 16), Item(1042).At(5, 13), Item(1042).At(5, 11))
            .OnCleared(r => r
                .OpenDoor(room31ToRoom30)
                .Say(Game18NConstString.QuickMissionComplete));

        room33.OnEnter(r => r
            .OpenDoor(room33ToRoom32)
            .Say(LanguageKey.TIMESPACE_DOOR_IS_OPEN));

        Trap(room35, 15, Monster(242).At(13, 22), Monster(242).At(11, 19), Monster(242).At(12, 17),
                Monster(242).At(12, 11), Monster(242).At(11, 22).Bonus())
            .OnCleared(r => r
                .OpenDoor(room35ToRoom34)
                .Say(Game18NConstString.QuickMissionComplete));

        Guards(room37, Monster(237).At(14, 16), Monster(237).At(13, 22), Monster(234).At(12, 7), Monster(234).At(9, 19).Bonus())
            .Spawn(Item(1042).At(7, 14), Item(1042).At(7, 11))
            .OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(100)))
            .OnCleared(r => r
                .OpenDoor(room37ToRoom36)
                .AddTime(TimeSpan.FromSeconds(150))
                .Say(Game18NConstString.QuickMissionComplete)
                .StopRoomClock());

        Skeletons(room38, Monster(236).At(7, 11), Monster(236).At(13, 22), Monster(236).At(17, 12), Monster(236).At(5, 13).Bonus());

        room40.Spawn(Monster(237).At(23, 18), Monster(228).At(12, 9), Monster(237).At(8, 18), Monster(228).At(6, 9).Bonus())
            .OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(180)))
            .OnKills(1, r => r.Spawn(Monster(237).At(14, 18), Monster(237).At(18, 18)))
            .OnKills(3, r => r.Spawn(Monster(228).At(17, 9), Monster(228).At(21, 9)))
            .OnKills(5, r => r.Spawn(Monster(225).At(20, 13)))
            .OnKills(6, r => r.Spawn(Monster(225).At(10, 14)))
            .OnCleared(r => r
                .OpenDoor(room40ToRoom41, room40ToRoom39)
                .AddTime(TimeSpan.FromSeconds(200))
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED)
                .StopRoomClock());

        Skeletons(room42, Monster(236).At(6, 17), Monster(236).At(5, 11).Bonus(), Monster(236).At(7, 8), Monster(236).At(7, 18));

        room44.Spawn(Monster(237).At(23, 18), Monster(228).At(12, 9), Monster(237).At(8, 17).Bonus(), Monster(228).At(6, 9))
            .OnKills(1, r => r.Spawn(Monster(237).At(14, 18), Monster(237).At(18, 18)))
            .OnKills(3, r => r.Spawn(Monster(228).At(17, 9), Monster(228).At(21, 9), Monster(231).At(22, 10)))
            .OnKills(5, r => r.Spawn(Monster(225).At(20, 13)))
            .OnKills(6, r => r.Spawn(Monster(225).At(16, 14)))
            .OnCleared(r => r
                .OpenDoor(room44ToRoom43)
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED)
                .OpenDoor(room43ToRoom45)
                .Say(Game18NConstString.QuickMissionComplete));

        Skeletons(room45, Monster(236).At(9, 5), Monster(236).At(24, 23), Monster(236).At(8, 23).Bonus(), Monster(236).At(5, 5));

        room48.OnEnter(r => r.Dialog(6291));
    }
}

return new TimeSpace57();
