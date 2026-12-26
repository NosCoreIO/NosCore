public class TimeSpace58 : TimeSpaceScript
{
    public TimeSpace58() : base(58, LanguageKey.TIMESPACE_58_TITLE)
    {
        Levels(63, 99);
        MonsterLevel(147, 59);
        MonsterLevel(150, 60);
        MonsterLevel(153, 62);
        Start(11, 10);
        Requires(1012, 6);
        Lives(1);
        Clock(TimeSpan.FromSeconds(600));
        ProtectNpc();
        Special(2048, 30);
        Reward(1034, 1);
        Reward(1087, 1);
        Reputation(630);

        var room1 = Room(4814, 0, 5);
        var room2 = Room(4809, 1, 5);
        var room3 = Room(4802, 1, 6);
        var room4 = Room(4804, 2, 6);
        var room5 = Room(4815, 2, 5);
        var room6 = Room(4807, 2, 7);
        var room7 = Room(4803, 2, 8);
        var room8 = Room(4812, 1, 8);
        var room9 = Room(4813, 1, 7);
        var room10 = Room(4806, 3, 8);
        var room11 = Room(4810, 4, 8);
        var room12 = Room(4812, 4, 7);
        var room13 = Room(4805, 5, 7);
        var room14 = Room(4811, 1, 9);
        var room15 = Room(4806, 2, 9);
        var room16 = Room(4806, 3, 9);
        var room17 = Room(4806, 4, 9);
        var room18 = Room(4803, 5, 9);
        var room19 = Room(4812, 5, 8);
        var room20 = Room(4810, 6, 8);
        var room21 = Room(4809, 6, 7);
        var room22 = Room(4805, 6, 9);
        var room23 = Room(4805, 7, 9);
        var room24 = Room(4803, 8, 9);
        var room25 = Room(4809, 8, 8);
        var room26 = Room(4814, 7, 8);
        var room27 = Room(4803, 9, 9);
        var room28 = Room(4807, 9, 8);
        var room29 = Room(4804, 9, 7);
        var room30 = Room(4814, 8, 7);
        var room31 = Room(4809, 9, 6);
        var room32 = Room(4805, 8, 6);
        var room33 = Room(4811, 7, 6);
        var room34 = Room(4810, 10, 9);
        var room35 = Room(4807, 10, 8);
        var room36 = Room(4807, 10, 7);
        var room37 = Room(4807, 10, 6);
        var room38 = Room(4809, 10, 5);
        var room39 = Room(4803, 9, 5);
        var room40 = Room(4805, 8, 5);
        var room41 = Room(4801, 7, 5);
        var room42 = Room(4812, 6, 5);
        var room43 = Room(4813, 6, 6);
        var room44 = Room(4807, 9, 4);
        var room45 = Room(4812, 9, 3);

        room1.Portal(new(29, 14), room2, new(1, 14), locked: false);

        room2.Portal(new(15, 28), room3, new(15, 0), locked: false);
        room2.Portal(new(1, 14), room1, new(29, 14), locked: false);

        room3.Portal(new(15, 0), room2, new(15, 28), locked: false);
        room3.Portal(new(29, 14), room4, new(1, 14), locked: false);
        room3.Portal(new(15, 28), room9, new(15, 0), locked: false);

        room4.Portal(new(15, 0), room5, new(15, 28), locked: false);
        room4.Portal(new(15, 28), room6, new(15, 0), locked: false);
        room4.Portal(new(1, 14), room3, new(29, 14), locked: false);

        var room5ToRoom4 = room5.Portal(new(15, 28), room4, new(15, 0));

        room6.Portal(new(15, 0), room4, new(15, 28), locked: false);
        room6.Portal(new(15, 28), room7, new(15, 0), locked: false);

        room7.Portal(new(15, 0), room6, new(15, 28), locked: false);
        room7.Portal(new(28, 14), room10, new(1, 14), locked: false);
        room7.Portal(new(1, 14), room8, new(29, 14), locked: false);

        room8.Portal(new(29, 14), room7, new(1, 14), locked: false);
        room8.Portal(new(15, 28), room14, new(15, 0), locked: false);

        var room9ToRoom3 = room9.Portal(new(15, 0), room3, new(15, 28));

        room10.Portal(new(29, 14), room11, new(1, 14), locked: false);
        room10.Portal(new(1, 14), room7, new(28, 14), locked: false);

        room11.Portal(new(15, 0), room12, new(15, 28), locked: false);
        room11.Portal(new(1, 14), room10, new(29, 14), locked: false);

        var room12ToRoom13 = room12.Portal(new(29, 14), room13, new(1, 14));
        var room12ToRoom11 = room12.Portal(new(15, 28), room11, new(15, 0));

        room13.Portal(new(28, 14), room21, new(1, 14), locked: false);
        room13.Portal(new(1, 14), room12, new(29, 14), locked: false);

        room14.Portal(new(15, 0), room8, new(15, 28), locked: false);
        room14.Portal(new(29, 14), room15, new(1, 14), locked: false);

        room15.Portal(new(29, 14), room16, new(1, 14), locked: false);
        room15.Portal(new(1, 14), room14, new(29, 14), locked: false);

        var room16ToRoom17 = room16.Portal(new(29, 14), room17, new(1, 14));
        var room16ToRoom15 = room16.Portal(new(1, 14), room15, new(29, 14));

        room17.Portal(new(29, 14), room18, new(1, 14), locked: false);
        room17.Portal(new(1, 14), room16, new(29, 14), locked: false);

        room18.Portal(new(15, 0), room19, new(15, 28), locked: false);
        room18.Portal(new(28, 14), room22, new(1, 14), locked: false);
        room18.Portal(new(1, 14), room17, new(29, 14), locked: false);

        room19.Portal(new(29, 14), room20, new(1, 14), locked: false);
        room19.Portal(new(15, 28), room18, new(15, 0));

        room20.Portal(new(15, 0), room21, new(15, 28), locked: false);
        room20.Portal(new(1, 14), room19, new(29, 14), locked: false);

        room21.Portal(new(15, 28), room20, new(15, 0), locked: false);
        room21.Portal(new(1, 14), room13, new(28, 14), locked: false);

        room22.Portal(new(28, 14), room23, new(1, 14), locked: false);
        room22.Portal(new(1, 14), room18, new(28, 14), locked: false);

        room23.Portal(new(28, 14), room24, new(1, 14), locked: false);
        room23.Portal(new(1, 14), room22, new(28, 14), locked: false);

        room24.Portal(new(15, 0), room25, new(15, 28), locked: false);
        room24.Portal(new(28, 14), room27, new(1, 14), locked: false);
        room24.Portal(new(1, 14), room23, new(28, 14), locked: false);

        room25.Portal(new(15, 28), room24, new(15, 0), locked: false);
        room25.Portal(new(1, 14), room26, new(29, 14), locked: false);

        var room26ToRoom25 = room26.Portal(new(29, 14), room25, new(1, 14));

        var room27ToRoom28 = room27.Portal(new(15, 0), room28, new(15, 28));
        var room27ToRoom34 = room27.Portal(new(28, 14), room34, new(1, 14));
        var room27ToRoom24 = room27.Portal(new(1, 14), room24, new(28, 14));

        room28.Portal(new(15, 0), room29, new(15, 28), locked: false);
        room28.Portal(new(15, 28), room27, new(15, 0), locked: false);

        room29.Portal(new(15, 0), room31, new(15, 28), locked: false);
        room29.Portal(new(15, 28), room28, new(15, 0), locked: false);
        room29.Portal(new(1, 14), room30, new(29, 14), locked: false);

        var room30ToRoom29 = room30.Portal(new(29, 14), room29, new(1, 14));

        var room31ToRoom29 = room31.Portal(new(15, 28), room29, new(15, 0));
        var room31ToRoom32 = room31.Portal(new(1, 14), room32, new(28, 14));

        room32.Portal(new(28, 14), room31, new(1, 14), locked: false);
        room32.Portal(new(1, 14), room33, new(29, 14), locked: false);

        room33.Portal(new(15, 0), room41, new(15, 28));
        room33.Portal(new(29, 14), room32, new(1, 14), locked: false);

        room34.Portal(new(15, 0), room35, new(15, 28), locked: false);
        room34.Portal(new(1, 14), room27, new(28, 14), locked: false);

        room35.Portal(new(15, 0), room36, new(15, 28), locked: false);
        room35.Portal(new(15, 28), room34, new(15, 0), locked: false);

        var room36ToRoom37 = room36.Portal(new(15, 0), room37, new(15, 28));
        var room36ToRoom35 = room36.Portal(new(15, 28), room35, new(15, 0));

        room37.Portal(new(15, 0), room38, new(15, 28), locked: false);
        room37.Portal(new(15, 28), room36, new(15, 0), locked: false);

        room38.Portal(new(15, 28), room37, new(15, 0), locked: false);
        room38.Portal(new(1, 14), room39, new(28, 14), locked: false);

        room39.Portal(new(15, 0), room44, new(15, 28), locked: false);
        room39.Portal(new(28, 14), room38, new(1, 14), locked: false);
        room39.Portal(new(1, 14), room40, new(28, 14), locked: false);

        room40.Portal(new(28, 14), room39, new(1, 14), locked: false);
        room40.Portal(new(1, 14), room41, new(29, 14), locked: false);

        room41.Portal(new(29, 14), room40, new(1, 14), locked: false);
        room41.Portal(new(15, 28), room33, new(15, 0), locked: false);
        room41.Portal(new(1, 14), room42, new(29, 14), locked: false);

        room42.Portal(new(29, 14), room41, new(1, 14), locked: false);
        room42.Portal(new(15, 28), room43, new(15, 0), locked: false);

        var room43ToRoom42 = room43.Portal(new(15, 0), room42, new(15, 28));

        var room44ToRoom45 = room44.Portal(new(15, 0), room45, new(15, 28));
        var room44ToRoom39 = room44.Portal(new(15, 28), room39, new(15, 0));

        room45.Portal(new(15, 28), room44, new(15, 0), locked: false);
        room45.Exit(new(29, 14), locked: false);

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        void Patrol(IRoom room, params IMonster[] monsters) => room.Spawn(monsters);

        void Pair(IRoom room, params IMonster[] monsters) => room.Spawn(monsters)
            .OnKills(1, r => r.Spawn(Monster(243).At(9, 11)))
            .OnKills(2, r => r.Spawn(Monster(237).At(17, 14)));

        IRoom Arena(IRoom room, params IMonster[] monsters) => room.Spawn(monsters)
            .OnKills(2, r => r.Spawn(Monster(245).At(20, 13)))
            .OnKills(3, r => r.Spawn(Monster(234).At(14, 12), Monster(234).At(15, 12)))
            .OnKills(4, r => r.Spawn(Monster(245).At(22, 12)))
            .OnKills(7, r => r.Spawn(Monster(243).At(9, 18), Monster(243).At(21, 19)));

        IRoom Lancers(IRoom room, params IMonster[] monsters) => room.Spawn(monsters)
            .OnKills(4, r => r.Spawn(Monster(228).At(11, 9)))
            .OnKills(5, r => r.Spawn(Monster(265).At(20, 12)))
            .OnKills(6, r => r.Spawn(Monster(265).At(9, 14)));

        IRoom Columns(IRoom room, short x, params IMonster[] monsters) => room.Spawn(monsters)
            .OnKills(2, r => r.Spawn(Monster(237).At(x, 10), Monster(237).At(x, 13), Monster(237).At(15, 9)))
            .OnKills(5, r => r.Spawn(
                Monster(237).At(x, 17), Monster(237).At(15, 18), Monster(237).At(17, 20), Monster(237).At(19, 21)));

        room2.Spawn(Npc(335).At(13, 16).Protected().Escort(), Npc(326).At(12, 12).Protected().Escort())
            .OnEnter(r => r
                .Say(LanguageKey.TIMESPACE_CENIL_ARRIVES)
                .Dialog(6292));

        Patrol(room3, Monster(205).At(18, 13), Monster(237).At(17, 20), Monster(237).At(12, 15));

        Arena(room5, Monster(225).At(18, 16), Monster(225).At(16, 16), Monster(225).At(12, 16), Monster(245).At(10, 12),
                Monster(245).At(8, 12))
            .OnCleared(r => r
                .Unlock(room5ToRoom4)
                .AddTime(TimeSpan.FromSeconds(200))
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED));

        Pair(room7, Monster(243).At(18, 14), Monster(237).At(15, 3), Monster(243).At(11, 13));

        Arena(room9, Monster(225).At(19, 16), Monster(225).At(16, 17), Monster(225).At(10, 14), Monster(245).At(9, 13),
                Monster(245).At(8, 12))
            .OnCleared(r => r
                .Unlock(room9ToRoom3)
                .AddTime(TimeSpan.FromSeconds(100))
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED));

        Pair(room10, Monster(243).At(9, 15), Monster(237).At(9, 7), Monster(243).At(9, 18));

        Lancers(room12, Monster(237).At(22, 18), Monster(237).At(19, 21), Monster(237).At(18, 7), Monster(237).At(13, 5))
            .OnKills(2, r => r.Spawn(Monster(228).At(11, 17), Monster(228).At(11, 19)))
            .OnKills(3, r => r.Spawn(Monster(231).At(12, 19)))
            .Spawn(Item(1042).At(6, 8), Item(1042).At(6, 6))
            .OnCleared(r => r
                .Unlock(room12ToRoom13, room12ToRoom11)
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED));

        Patrol(room14, Monster(205).At(20, 13), Monster(237).At(16, 13), Monster(237).At(19, 17));

        Columns(room16, 14, Monster(237).At(19, 5), Monster(237).At(19, 7))
            .Spawn(Item(1042).At(23, 21))
            .OnCleared(r => r
                .Unlock(room16ToRoom17, room16ToRoom15)
                .AddTime(TimeSpan.FromSeconds(200))
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED));

        Patrol(room18, Monster(205).At(22, 16), Monster(237).At(21, 21), Monster(237).At(23, 15));

        room19.Spawn(Item(1042).At(8, 22), Item(1042).At(6, 22));

        Pair(room20, Monster(243).At(16, 13), Monster(237).At(15, 8), Monster(243).At(16, 17));

        Patrol(room21, Monster(205).At(21, 13), Monster(237).At(16, 18), Monster(237).At(15, 21));

        Patrol(room23, Monster(205).At(22, 9), Monster(237).At(17, 19), Monster(237).At(5, 16));

        Pair(room24, Monster(243).At(17, 24), Monster(237).At(4, 4), Monster(243).At(10, 16));

        Columns(room26, 14, Monster(237).At(20, 6), Monster(237).At(18, 6))
            .Spawn(Item(1042).At(5, 15), Item(1042).At(5, 12))
            .OnCleared(r => r
                .Unlock(room26ToRoom25)
                .AddTime(TimeSpan.FromSeconds(300))
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED));

        room27.Spawn(Npc(325).At(9, 20).Ally(), Npc(325).At(9, 13).Ally(), Npc(325).At(9, 8).Ally(), Npc(325).At(8, 16).Ally())
            .OnEnter(r => r.Dialog(6293))
            .OnDialogClosed(6293, r => r
                .Spawn(Monster(147).At(15, 15))
                .StartRoomClock(TimeSpan.FromSeconds(300)))
            .Every(TimeSpan.FromSeconds(30), r => Reinforce(r), times: 10)
            .OnClockOut(r => r
                .Unlock(room27ToRoom28, room27ToRoom34, room27ToRoom24)
                .Dialog(6294));

        Pair(room28, Monster(243).At(21, 5), Monster(237).At(26, 15), Monster(243).At(5, 4));

        room30.Spawn(Monster(218).At(17, 17), Monster(218).At(17, 12), Monster(218).At(16, 20), Monster(218).At(16, 8),
                Monster(218).At(14, 7), Monster(218).At(13, 22), Monster(220).At(13, 14))
            .OnCleared(r => r
                .Unlock(room30ToRoom29)
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED));

        Lancers(room31, Monster(237).At(21, 20), Monster(237).At(20, 22), Monster(237).At(19, 7), Monster(237).At(15, 5))
            .OnKills(2, r => r.Spawn(Monster(228).At(11, 17), Monster(228).At(11, 19), Monster(231).At(12, 18)))
            .OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(100)))
            .OnCleared(r => r
                .Unlock(room31ToRoom32, room31ToRoom29)
                .AddTime(TimeSpan.FromSeconds(300))
                .Say(Game18NConstString.QuickMissionComplete)
                .StopRoomClock());

        Pair(room33, Monster(243).At(20, 14), Monster(237).At(4, 6), Monster(243).At(26, 23));

        Pair(room34, Monster(243).At(24, 20), Monster(237).At(13, 8), Monster(243).At(9, 8));

        Lancers(room36, Monster(237).At(22, 18), Monster(237).At(19, 21), Monster(237).At(18, 7), Monster(237).At(15, 5))
            .OnKills(2, r => r.Spawn(Monster(228).At(11, 17), Monster(228).At(11, 19)))
            .OnKills(3, r => r.Spawn(Monster(231).At(11, 19)))
            .OnCleared(r => r
                .Unlock(room36ToRoom37, room36ToRoom35)
                .AddTime(TimeSpan.FromSeconds(200))
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED));

        Pair(room38, Monster(243).At(15, 15), Monster(237).At(26, 5), Monster(243).At(18, 7));

        Pair(room40, Monster(243).At(15, 22), Monster(237).At(14, 10), Monster(243).At(7, 4));

        Arena(room43, Monster(225).At(18, 17), Monster(225).At(16, 16), Monster(225).At(12, 16), Monster(245).At(9, 13),
                Monster(245).At(8, 12))
            .Spawn(Item(1042).At(23, 22), Item(1042).At(14, 22), Item(1042).At(6, 22))
            .OnCleared(r => r
                .Unlock(room43ToRoom42)
                .AddTime(TimeSpan.FromSeconds(120))
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED));

        Columns(room44, 12, Monster(237).At(20, 10), Monster(237).At(18, 6))
            .OnCleared(r => r
                .Unlock(room44ToRoom45, room44ToRoom39)
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED));

        room45.OnEnter(r => r.Dialog(6295));
    }

    private static void Reinforce(RoomEvent room) => room
        .Spawn(Monster(147).Anywhere().Count(2), Monster(150).Anywhere().Count(2), Monster(153).Anywhere())
        .Say(Game18NConstString.EnemiesReinforcements);
}

return new TimeSpace58();
