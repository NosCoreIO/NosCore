public class TimeSpace52 : TimeSpaceScript
{
    public TimeSpace52() : base(52, LanguageKey.TIMESPACE_52_TITLE)
    {
        Levels(59, 99);
        MonsterLevel(116, 56);
        MonsterLevel(119, 56);
        MonsterLevel(122, 56);
        Start(7, 8);
        Requires(1012, 5);
        Lives(1);
        Clock(TimeSpan.FromSeconds(700));
        Draw(31, 1);
        Draw(45, 1);
        Draw(59, 1);
        Special(222, 1);
        Reward(1013, 1);
        Reward(1087, 1);
        Reputation(885);

        var room1 = Room(4614, 0, 6);
        var room2 = Room(4605, 1, 6);
        var room3 = Room(4609, 2, 6);
        var room4 = Room(4610, 2, 7);
        var room5 = Room(4612, 1, 7);
        var room6 = Room(4602, 1, 8);
        var room7 = Room(4605, 2, 8);
        var room8 = Room(4611, 1, 9);
        var room9 = Room(4616, 2, 9);
        var room10 = Room(4600, 3, 8);
        var room11 = Room(4611, 3, 9);
        var room12 = Room(4616, 4, 9);
        var room13 = Room(4610, 4, 8);
        var room14 = Room(4615, 4, 7);
        var room15 = Room(4608, 3, 7);
        var room16 = Room(4612, 3, 6);
        var room17 = Room(4606, 4, 6);
        var room18 = Room(4609, 5, 6);
        var room19 = Room(4608, 5, 7);
        var room20 = Room(4608, 5, 8);
        var room21 = Room(4611, 5, 9);
        var room22 = Room(4605, 6, 9);
        var room23 = Room(4605, 7, 9);
        var room24 = Room(4603, 8, 9);
        var room25 = Room(4616, 9, 9);
        var room26 = Room(4608, 8, 8);
        var room27 = Room(4612, 8, 7);
        var room28 = Room(4604, 9, 7);
        var room29 = Room(4611, 9, 8);
        var room30 = Room(4609, 9, 6);
        var room31 = Room(4614, 8, 6);
        var room32 = Room(4622, 10, 8);

        room1.Portal(new(17, 8), room2, new(0, 8), locked: false);
        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.Portal(new(17, 8), room3, new(0, 8), locked: false);
        room2.Portal(new(0, 8), room1, new(17, 8), locked: false);

        room3.Portal(new(9, 17), room4, new(8, 0), locked: false);
        room3.Portal(new(0, 8), room2, new(17, 8), locked: false);

        room4.Portal(new(8, 0), room3, new(9, 17), locked: false);
        room4.Portal(new(0, 8), room5, new(17, 8), locked: false);

        room5.Portal(new(17, 8), room4, new(0, 8), locked: false);
        room5.Portal(new(9, 17), room6, new(8, 0), locked: false);

        room6.Portal(new(8, 0), room5, new(9, 17), locked: false);
        room6.Portal(new(17, 8), room7, new(0, 8), locked: false);
        room6.Portal(new(9, 17), room8, new(8, 0), locked: false);

        room7.Portal(new(17, 8), room10, new(0, 8), locked: false);
        room7.Portal(new(0, 8), room6, new(17, 8), locked: false);

        room8.Portal(new(8, 0), room6, new(9, 17), locked: false);
        room8.Portal(new(17, 8), room9, new(0, 8), locked: false);

        var room9ToRoom8 = room9.Portal(new(0, 8), room8, new(17, 8));

        room10.Portal(new(8, 0), room15, new(9, 17), locked: false);
        room10.Portal(new(17, 8), room13, new(0, 8), locked: false);
        room10.Portal(new(9, 17), room11, new(8, 0), locked: false);
        room10.Portal(new(0, 8), room7, new(17, 8), locked: false);

        room11.Portal(new(8, 0), room10, new(9, 17), locked: false);
        room11.Portal(new(17, 8), room12, new(0, 8), locked: false);

        var room12ToRoom11 = room12.Portal(new(0, 8), room11, new(17, 8));

        room13.Portal(new(8, 0), room14, new(9, 17), locked: false);
        room13.Portal(new(0, 8), room10, new(17, 8), locked: false);

        var room14ToRoom13 = room14.Portal(new(9, 17), room13, new(8, 0));

        room15.Portal(new(8, 0), room16, new(9, 17), locked: false);
        room15.Portal(new(9, 17), room10, new(8, 0), locked: false);

        room16.Portal(new(17, 8), room17, new(0, 8), locked: false);
        room16.Portal(new(9, 17), room15, new(8, 0), locked: false);

        room17.Portal(new(17, 8), room18, new(0, 8), locked: false);
        room17.Portal(new(0, 8), room16, new(17, 8), locked: false);

        room18.Portal(new(9, 17), room19, new(8, 0), locked: false);
        room18.Portal(new(0, 8), room17, new(17, 8), locked: false);

        room19.Portal(new(8, 0), room18, new(9, 17), locked: false);
        room19.Portal(new(9, 17), room20, new(8, 0), locked: false);

        var room20ToRoom19 = room20.Portal(new(8, 0), room19, new(9, 17));
        var room20ToRoom21 = room20.Portal(new(9, 17), room21, new(8, 0));

        var room21ToRoom20 = room21.Portal(new(8, 0), room20, new(9, 17));
        var room21ToRoom22 = room21.Portal(new(17, 8), room22, new(0, 8));

        var room22ToRoom23 = room22.Portal(new(17, 8), room23, new(0, 8));
        var room22ToRoom21 = room22.Portal(new(0, 8), room21, new(17, 8));

        var room23ToRoom24 = room23.Portal(new(17, 8), room24, new(0, 8));
        var room23ToRoom22 = room23.Portal(new(0, 8), room22, new(17, 8));

        var room24ToRoom26 = room24.Portal(new(8, 0), room26, new(9, 17));
        room24.Portal(new(17, 8), room25, new(0, 8), locked: false);
        room24.Portal(new(0, 8), room23, new(17, 8), locked: false);

        var room25ToRoom24 = room25.Portal(new(0, 8), room24, new(17, 8));
        var room25Lever1 = room25.Lever(new(5, 8));

        room26.Portal(new(8, 0), room27, new(9, 17), locked: false);
        room26.Portal(new(9, 17), room24, new(8, 0), locked: false);

        room27.Portal(new(17, 8), room28, new(0, 8), locked: false);
        room27.Portal(new(9, 17), room26, new(8, 0), locked: false);

        room28.Portal(new(8, 0), room30, new(9, 17), locked: false);
        room28.Portal(new(9, 17), room29, new(8, 0), locked: false);
        room28.Portal(new(0, 8), room27, new(17, 8), locked: false);

        room29.Portal(new(8, 0), room28, new(9, 17), locked: false);
        var room29ToRoom32 = room29.Portal(new(17, 8), room32, new(0, 8));

        room30.Portal(new(9, 17), room28, new(8, 0), locked: false);
        room30.Portal(new(0, 8), room31, new(17, 8), locked: false);

        var room31ToRoom30 = room31.Portal(new(17, 8), room30, new(0, 8));

        var room32Exit = room32.Exit(new(17, 8));
        var room32ToRoom29 = room32.Portal(new(0, 8), room29, new(17, 8));

        room2.OnEnter(r => r.Dialog(6261));

        room7.OnEnter(r => r.Dialog(6262));

        room9.OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(180)))
            .Every(TimeSpan.FromSeconds(30), r => r.Spawn(Monster(122).Anywhere().Count(4)), times: 6)
            .OnClockOut(r => r
                .Dismiss(122)
                .OpenDoor(room9ToRoom8)
                .Say(Game18NConstString.QuickMissionComplete));

        room12.OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(180)))
            .Every(TimeSpan.FromSeconds(30), r => r.Spawn(Monster(122).Anywhere().Count(3)), times: 6)
            .OnClockOut(r => r
                .Dismiss(122)
                .OpenDoor(room12ToRoom11)
                .Say(Game18NConstString.QuickMissionComplete));

        room14.OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(120)))
            .Every(TimeSpan.FromSeconds(30), r => r.Spawn(Monster(122).Anywhere().Count(6).Level(60)), times: 4)
            .OnClockOut(r => r
                .Dismiss(122)
                .OpenDoor(room14ToRoom13)
                .Say(Game18NConstString.QuickMissionComplete));

        room15.OnEnter(r => r.Dialog(6263));

        room17.OnEnter(r => r.Dialog(6264));

        room20.OnEnter(r => r.Dialog(6265))
            .OnDialogClosed(6265, r => r.Spawn(Monster(329).At(8, 12).Bonus()))
            .OnCleared(r => r
                .OpenDoor(room20ToRoom19, room20ToRoom21)
                .AddTime(TimeSpan.FromSeconds(300))
                .Dialog(6266));

        room21.Spawn(Monster(116).At(16, 8).Bonus(), Monster(116).At(14, 9), Monster(116).At(13, 7), Monster(116).At(9, 10))
            .OnKills(2, r => r.Spawn(Monster(122).At(11, 7)))
            .OnKills(3, r => r.Spawn(Monster(122).At(7, 8)))
            .OnKills(4, r => r.Spawn(Monster(122).At(8, 4)))
            .OnCleared(r => r
                .OpenDoor(room21ToRoom20, room21ToRoom22)
                .Say(Game18NConstString.QuickMissionComplete));

        IRoom Ambush(IRoom room, params IMonster[] monsters) => room.Spawn(monsters)
            .OnKills(1, r => r.Spawn(Monster(116).At(9, 8), Monster(119).At(11, 10)))
            .OnKills(2, r => r.Spawn(Monster(119).At(7, 10)))
            .OnKills(3, r => r.Spawn(Monster(122).At(9, 6)))
            .OnKills(6, r => r.Spawn(Monster(122).At(5, 8)));

        Ambush(room22, Monster(116).At(14, 9), Monster(116).At(10, 9), Monster(116).At(6, 7).Bonus(), Monster(116).At(3, 8))
            .OnCleared(r => r
                .OpenDoor(room22ToRoom21, room22ToRoom23)
                .Say(Game18NConstString.QuickMissionComplete));

        Ambush(room23, Monster(116).At(14, 9), Monster(116).At(12, 8), Monster(116).At(7, 8).Bonus(), Monster(116).At(3, 8))
            .OnCleared(r => r
                .OpenDoor(room23ToRoom22, room23ToRoom24)
                .AddTime(TimeSpan.FromSeconds(200))
                .Say(Game18NConstString.QuickMissionComplete));

        room25.Spawn(Monster(122).At(3, 9), Monster(122).At(3, 6).Bonus())
            .Spawn(Item(1042).At(10, 8), Item(1042).At(9, 10))
            .OnKills(2, r => r.Spawn(Monster(122).At(8, 9), Monster(122).At(9, 7)));
        room25Lever1.OnUse(r => r
            .StartClock(TimeSpan.FromSeconds(500))
            .OpenDoor(room25ToRoom24, room24ToRoom26));

        room27.Spawn(Npc(323).At(9, 9))
            .OnEnter(r => r.Dialog(6267));

        room31.Spawn(Monster(116).At(14, 9).Bonus(), Monster(116).At(15, 9), Monster(116).At(13, 10))
            .Spawn(Item(1042).At(8, 12), Item(1042).At(6, 11))
            .OnKills(1, r => r.Spawn(Monster(119).At(7, 10), Monster(116).At(13, 9)))
            .OnKills(2, r => r.Spawn(Monster(119).At(7, 8)))
            .OnKills(4, r => r.Spawn(Monster(122).At(10, 10)))
            .OnKills(5, r => r.Spawn(Monster(122).At(9, 8), Monster(122).At(11, 8)))
            .OnCleared(r => r
                .OpenDoor(room31ToRoom30)
                .Unlock(room29ToRoom32)
                .Say(LanguageKey.TIMESPACE_EXIT_HAS_OPENED));

        room32.OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(180)))
            .Every(TimeSpan.FromSeconds(30), r => r.Spawn(
                Monster(116).Anywhere().Count(2),
                Monster(119).Anywhere().Count(2),
                Monster(122).Anywhere()), times: 6)
            .OnClockOut(r => r
                .Dismiss(116, 119, 122)
                .OpenDoor(room32Exit)
                .OpenDoor(room32ToRoom29)
                .Say(LanguageKey.TIMESPACE_TRAPPED)
                .Dialog(6269));
    }
}

return new TimeSpace52();
