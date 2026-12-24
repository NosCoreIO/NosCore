public class TimeSpace62 : TimeSpaceScript
{
    public TimeSpace62() : base(62, LanguageKey.TIMESPACE_62_TITLE)
    {
        Levels(65, 99);
        MonsterLevel(316, 65);
        Start(6, 8);
        Requires(1012, 6);
        Lives(3);
        Clock(TimeSpan.FromSeconds(350));
        ProtectNpc();
        Objective(ObjectiveKind.KillMonster, 254, 20);
        Special(1012, 99);
        Reward(2131, 4);
        Reward(1087, 1);
        Reputation(975);

        var room1 = Room(4715, 0, 6);
        var room2 = Room(4709, 1, 6);
        var room3 = Room(4708, 1, 7);
        var room4 = Room(4711, 1, 8);
        var room5 = Room(4710, 2, 8);
        var room6 = Room(4708, 2, 7);
        var room7 = Room(4712, 2, 6);
        var room8 = Room(4709, 3, 6);
        var room9 = Room(4708, 3, 7);
        var room10 = Room(4711, 3, 8);
        var room11 = Room(4710, 4, 8);
        var room12 = Room(4708, 4, 7);
        var room13 = Room(4712, 4, 6);
        var room14 = Room(4709, 5, 6);
        var room15 = Room(2100, 5, 7);
        var room16 = Room(4711, 5, 8);
        var room17 = Room(4710, 6, 8);
        var room18 = Room(4708, 6, 7);
        var room19 = Room(4712, 6, 6);
        var room20 = Room(4709, 7, 6);
        var room21 = Room(4708, 7, 7);
        var room22 = Room(4711, 7, 8);
        var room23 = Room(4710, 8, 8);
        var room24 = Room(4717, 8, 7);

        room1.Portal(new(17, 9), room2, new(0, 9), locked: false);

        room2.Portal(new(8, 17), room3, new(8, 0), locked: false);
        room2.Portal(new(0, 9), room1, new(17, 9), locked: false);

        room3.Portal(new(8, 0), room2, new(8, 17), locked: false);
        room3.Portal(new(8, 17), room4, new(8, 0), locked: false);

        room4.Portal(new(8, 0), room3, new(8, 17), locked: false);
        room4.Portal(new(17, 9), room5, new(0, 9), locked: false);

        room5.Portal(new(8, 0), room6, new(8, 17), locked: false);
        room5.Portal(new(0, 9), room4, new(17, 9), locked: false);

        var room6ToRoom7 = room6.Portal(new(8, 0), room7, new(8, 17));
        var room6ToRoom5 = room6.Portal(new(8, 17), room5, new(8, 0));

        room7.Portal(new(17, 9), room8, new(0, 9), locked: false);
        room7.Portal(new(8, 17), room6, new(8, 0), locked: false);

        room8.Portal(new(8, 17), room9, new(8, 0), locked: false);
        room8.Portal(new(0, 9), room7, new(17, 9), locked: false);

        var room9ToRoom8 = room9.Portal(new(8, 0), room8, new(8, 17));
        var room9ToRoom10 = room9.Portal(new(8, 17), room10, new(8, 0));

        room10.Portal(new(8, 0), room9, new(8, 17), locked: false);
        room10.Portal(new(17, 9), room11, new(0, 9), locked: false);

        room11.Portal(new(8, 0), room12, new(8, 17), locked: false);
        room11.Portal(new(0, 9), room10, new(17, 9), locked: false);

        var room12ToRoom13 = room12.Portal(new(8, 0), room13, new(8, 17));
        var room12ToRoom11 = room12.Portal(new(8, 17), room11, new(8, 0));

        room13.Portal(new(17, 9), room14, new(0, 9), locked: false);
        room13.Portal(new(8, 17), room12, new(8, 0), locked: false);

        room14.Portal(new(8, 17), room15, new(34, 11), locked: false);
        room14.Portal(new(0, 9), room13, new(17, 9), locked: false);

        var room15ToRoom14 = room15.Portal(new(34, 11), room14, new(8, 17));
        var room15ToRoom16 = room15.Portal(new(32, 59), room16, new(8, 0));

        room16.Portal(new(8, 0), room15, new(32, 59), locked: false);
        room16.Portal(new(17, 9), room17, new(0, 9), locked: false);

        room17.Portal(new(8, 0), room18, new(8, 17), locked: false);
        room17.Portal(new(0, 9), room16, new(17, 9), locked: false);

        room18.Portal(new(8, 0), room19, new(8, 17), locked: false);
        room18.Portal(new(8, 17), room17, new(8, 0), locked: false);

        room19.Portal(new(17, 9), room20, new(0, 9), locked: false);
        room19.Portal(new(8, 17), room18, new(8, 0), locked: false);

        room20.Portal(new(8, 17), room21, new(8, 0), locked: false);
        room20.Portal(new(0, 9), room19, new(17, 9), locked: false);

        room21.Portal(new(8, 0), room20, new(8, 17), locked: false);
        room21.Portal(new(8, 17), room22, new(8, 0), locked: false);

        room22.Portal(new(8, 0), room21, new(8, 17), locked: false);
        room22.Portal(new(17, 9), room23, new(0, 9), locked: false);

        room23.Portal(new(8, 0), room24, new(22, 42), locked: false);
        room23.Portal(new(0, 9), room22, new(17, 9), locked: false);

        var room24ToRoom23 = room24.Portal(new(22, 42), room23, new(8, 0));

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        IRoom Demons(IRoom room, params IMonster[] monsters) => room.Spawn(monsters)
            .OnKills(1, r => r.Spawn(Monster(256).At(7, 8)))
            .OnKills(2, r => r.Spawn(Monster(256).At(7, 12), Monster(256).At(9, 8)));

        static void Reinforce(RoomEvent r) => r
            .Spawn(Monster(243).Anywhere(), Monster(243).Anywhere(), Monster(246).Anywhere())
            .Say(Game18NConstString.EnemiesReinforcements);

        room2.Spawn(Npc(315).At(3, 10).Escort(), Npc(335).At(3, 7).Escort())
            .OnEnter(r => r
                .Dialog(6305)
                .Say(Game18NConstString.NewGoal));

        room3.Spawn(Monster(261).At(11, 8).Bonus(), Monster(261).At(7, 11))
            .OnKills(1, r => r.Spawn(Monster(256).At(7, 4)))
            .OnKills(2, r => r.Spawn(Monster(256).At(7, 13), Monster(256).At(9, 8)));

        Demons(room5, Monster(261).At(11, 8).Bonus(), Monster(261).At(4, 9));

        room6.Spawn(Monster(246).At(9, 11), Monster(228).At(8, 6).Bonus(), Monster(246).At(7, 7))
            .OnKills(2, r => r.Spawn(Monster(261).At(7, 13), Monster(231).At(8, 10)))
            .OnKills(3, r => r.Spawn(Monster(261).At(10, 8)))
            .OnKills(4, r => r.Spawn(Monster(256).At(10, 14)))
            .OnCleared(r => r
                .OpenDoor(room6ToRoom7, room6ToRoom5)
                .AddTime(TimeSpan.FromSeconds(200))
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED));

        Demons(room7, Monster(261).At(7, 13), Monster(261).At(7, 10).Bonus());

        room9.Spawn(Monster(228).At(8, 13), Monster(228).At(10, 14).Bonus())
            .Spawn(Item(1042).At(5, 14))
            .OnKills(1, r => r.Spawn(Monster(246).At(6, 11)))
            .OnKills(2, r => r.Spawn(Monster(246).At(11, 10)))
            .OnKills(4, r => r.Spawn(Monster(261).At(9, 7), Monster(256).At(10, 5)))
            .OnKills(5, r => r.Spawn(Monster(256).At(8, 5)))
            .OnKills(6, r => r.Spawn(Monster(256).At(6, 5)))
            .OnCleared(r => r
                .OpenDoor(room9ToRoom8, room9ToRoom10)
                .AddTime(TimeSpan.FromSeconds(120))
                .Say(LanguageKey.TIMESPACE_EVERY_MONSTER_ELIMINATED));

        Demons(room11, Monster(261).At(12, 9), Monster(261).At(5, 7).Bonus());

        room12.Spawn(Monster(255).At(10, 15), Monster(255).At(8, 10), Monster(255).At(7, 15).Bonus())
            .Spawn(Item(1042).At(6, 11))
            .OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(180)))
            .Every(TimeSpan.FromSeconds(30), Reinforce, times: 6)
            .OnKills(2, r => r.Spawn(Monster(255).At(7, 5), Monster(255).At(10, 5)))
            .OnClockOut(r => r
                .OpenDoor(room12ToRoom13, room12ToRoom11)
                .AddTime(TimeSpan.FromSeconds(420))
                .Dialog(6306)
                .Say(Game18NConstString.NewGoal));

        Demons(room14, Monster(261).At(11, 10).Bonus(), Monster(261).At(6, 10));

        room15.Spawn(Item(1042).At(49, 13), Item(1042).At(29, 58), Item(1042).At(27, 58))
            .OnEnter(r => r.Dialog(6307))
            .OnDialogClosed(6307, r => r
                .Spawn(
                    Monster(150).At(41, 52), Monster(150).At(41, 48), Monster(150).At(41, 45), Monster(150).At(41, 42),
                    Monster(150).At(41, 31).Bonus(), Monster(150).At(41, 28), Monster(150).At(41, 25), Monster(150).At(41, 21),
                    Monster(147).At(36, 51), Monster(147).At(36, 47), Monster(147).At(36, 30), Monster(147).At(36, 24),
                    Monster(147).At(36, 21), Monster(147).At(35, 41), Monster(147).At(33, 39), Monster(147).At(33, 31),
                    Monster(147).At(32, 34), Monster(147).At(31, 37), Monster(316).At(35, 35))
                .Say(Game18NConstString.NewGoal))
            .OnKills(10, r => r.Spawn(
                Monster(153).At(39, 24), Monster(153).At(39, 27), Monster(153).At(39, 30), Monster(153).At(39, 32),
                Monster(153).At(39, 35), Monster(153).At(39, 38), Monster(153).At(39, 41), Monster(153).At(39, 43),
                Monster(153).At(39, 46), Monster(153).At(39, 49)))
            .OnCleared(r => r
                .OpenDoor(room15ToRoom14, room15ToRoom16)
                .AddTime(TimeSpan.FromSeconds(600))
                .Dialog(6308));

        Demons(room17, Monster(261).At(9, 12).Bonus(), Monster(261).At(9, 13));

        room18.OnEnter(r => r
            .Say(LanguageKey.TIMESPACE_CENIL_SURROUNDED_BY_DEMONS)
            .Dialog(6309)
            .Say(Game18NConstString.NewGoal));

        Demons(room19, Monster(261).At(12, 5), Monster(261).At(11, 10).Bonus());

        Demons(room21, Monster(261).At(8, 12).Bonus(), Monster(261).At(7, 8));

        room24.Spawn(Item(1042).At(27, 16), Item(1042).At(25, 16), Item(1042).At(17, 16), Item(1042).At(15, 16))
            .ClearedAfter(20, 254)
            .OnEnter(r => r
                .Dialog(6310)
                .Say(LanguageKey.TIMESPACE_PRINCESS_CATLOTTE_IN_THE_CENTRE))
            .OnDialogClosed(6310, r => r
                .Spawn(
                    Monster(253).At(32, 21), Monster(253).At(30, 21), Monster(253).At(28, 21), Monster(253).At(25, 21),
                    Monster(253).At(21, 21).Bonus(), Monster(253).At(17, 21), Monster(253).At(13, 21), Monster(253).At(10, 21))
                .Say(Game18NConstString.NewGoal))
            .OnKills(7, r => r.Spawn(Monster(254).At(16, 30)))
            .OnKills(8, r => r.Spawn(
                Monster(254).At(10, 29), Monster(254).At(12, 18), Monster(254).At(13, 28), Monster(254).At(16, 18),
                Monster(254).At(23, 18)))
            .OnKills(9, r => r.Spawn(Monster(254).At(30, 18)))
            .OnKills(10, r => r.Spawn(Monster(254).At(10, 25)))
            .OnKills(11, r => r.Spawn(Monster(254).At(14, 25)))
            .OnKills(12, r => r.Spawn(Monster(254).At(18, 25)))
            .OnKills(17, r => r.Spawn(
                Monster(254).At(17, 28), Monster(254).At(21, 25), Monster(254).At(21, 29), Monster(254).At(24, 26),
                Monster(254).At(24, 28), Monster(254).At(26, 28), Monster(254).At(27, 25)))
            .OnKills(25, r => r.Spawn(Monster(254).At(29, 29), Monster(254).At(30, 25), Monster(254).At(33, 25)))
            .OnCleared(r => r
                .OpenDoor(room24ToRoom23)
                .Say(Game18NConstString.QuickMissionComplete)
                .Dialog(6311)
                .Succeed());
    }
}

return new TimeSpace62();
