public class TimeSpace41 : TimeSpaceScript
{
    public TimeSpace41() : base(41, LanguageKey.TIMESPACE_41_TITLE)
    {
        Levels(51, 99);
        Start(12, 18);
        Requires(1012, 5);
        Lives(1);
        Clock(TimeSpan.FromSeconds(150));
        Objective(ObjectiveKind.UseObject, 1048, 1);
        Draw(28, 1);
        Draw(42, 1);
        Draw(56, 1);
        Special(2048, 15);
        Reward(2003, 2);
        Reward(1087, 1);
        Reputation(510);

        var room1 = Room(4303, 5, 0);
        var room2 = Room(4306, 5, 1);
        var room3 = Room(4306, 5, 2);
        var room4 = Room(4306, 5, 3);
        var room5 = Room(4311, 5, 4);
        var room6 = Room(4313, 6, 4);
        var room7 = Room(4309, 7, 4);
        var room8 = Room(4301, 7, 5);
        var room9 = Room(4306, 6, 5);
        var room10 = Room(4301, 6, 6);
        var room11 = Room(4308, 4, 4);
        var room12 = Room(4306, 4, 5);
        var room13 = Room(4301, 4, 6);

        room1.Portal(new(24, 36), room2, new(24, 3), locked: false);

        room2.Portal(new(24, 3), room1, new(24, 36), locked: false);
        room2.Portal(new(24, 36), room3, new(24, 3), locked: false);

        var room3To2 = room3.Portal(new(24, 3), room2, new(24, 36));
        var room3To4 = room3.Portal(new(24, 36), room4, new(24, 3));

        var room4To3 = room4.Portal(new(24, 3), room3, new(24, 36));
        var room4To5 = room4.Portal(new(24, 36), room5, new(24, 3));

        room5.Portal(new(24, 3), room4, new(24, 36), locked: false);
        room5.Portal(new(46, 18), room6, new(2, 20), locked: false);
        var room5To11 = room5.Portal(new(2, 20), room11, new(46, 18));

        room6.Portal(new(46, 18), room7, new(2, 20), locked: false);
        room6.Portal(new(24, 36), room9, new(24, 3), locked: false);
        room6.Portal(new(2, 20), room5, new(46, 18), locked: false);

        var room7To8 = room7.Portal(new(24, 36), room8, new(24, 3));
        var room7To6 = room7.Portal(new(2, 20), room6, new(46, 18));

        var room8To7 = room8.Portal(new(24, 3), room7, new(24, 36));

        var room9To6 = room9.Portal(new(24, 3), room6, new(24, 36));
        var room9To10 = room9.Portal(new(24, 36), room10, new(24, 3));

        var room10To9 = room10.Portal(new(24, 3), room9, new(24, 36));

        var room11To5 = room11.Portal(new(46, 18), room5, new(2, 20));
        var room11To12 = room11.Portal(new(24, 36), room12, new(24, 3));

        var room12To11 = room12.Portal(new(24, 3), room11, new(24, 36));
        var room12To13 = room12.Portal(new(24, 36), room13, new(24, 3));

        room13.Portal(new(24, 3), room12, new(24, 36), locked: false);

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.OnEnter(r => r
            .Dialog(6167)
            .Say(Game18NConstString.NewGoal));

        room3.Spawn(Monster(133).At(24, 13).Bonus(), Monster(133).At(24, 11), Monster(133).At(20, 13))
            .OnKills(1, r => r.Spawn(Monster(76).At(12, 18)))
            .OnKills(3, r => r.Spawn(Monster(76).At(25, 19)))
            .OnKills(4, r => r.Spawn(Monster(135).At(24, 20)))
            .OnKills(5, r => r.Spawn(Monster(135).At(24, 16)))
            .OnKills(6, r => r.Spawn(Monster(77).At(17, 13), Monster(70).At(24, 17)))
            .OnCleared(r => r
                .OpenDoor(room3To2, room3To4)
                .AddTime(TimeSpan.FromSeconds(140))
                .Say(Game18NConstString.QuickMissionComplete));

        room4.Spawn(Monster(133).At(24, 11).Bonus(), Monster(133).At(20, 14), Monster(133).At(17, 15))
            .OnKills(1, r => r.Spawn(Monster(76).At(12, 18)))
            .OnKills(3, r => r.Spawn(Monster(76).At(13, 19)))
            .OnKills(4, r => r.Spawn(Monster(135).At(20, 24)))
            .OnKills(5, r => r.Spawn(Monster(135).At(24, 16)))
            .OnKills(7, r => r.Spawn(Monster(77).At(19, 14), Monster(70).At(24, 14)))
            .OnCleared(r => r
                .OpenDoor(room4To3, room4To5)
                .AddTime(TimeSpan.FromSeconds(150))
                .Say(Game18NConstString.QuickMissionComplete));

        room7.Spawn(Monster(133).At(24, 13), Monster(133).At(22, 24).Bonus(), Monster(133).At(17, 12))
            .OnKills(1, r => r.Spawn(Monster(76).At(24, 18)))
            .OnKills(3, r => r.Spawn(Monster(76).At(24, 19)))
            .OnKills(4, r => r.Spawn(Monster(135).At(20, 14)))
            .OnKills(5, r => r.Spawn(Monster(135).At(24, 16), Monster(70).At(24, 17)))
            .OnKills(6, r => r.Spawn(Monster(77).At(24, 20)))
            .OnCleared(r => r
                .OpenDoor(room7To8, room7To6)
                .AddTime(TimeSpan.FromSeconds(120))
                .Say(Game18NConstString.QuickMissionComplete));

        room8.Spawn(Monster(133).At(24, 19), Monster(133).At(24, 17).Bonus(), Monster(133).At(23, 12))
            .Spawn(Item(1042).At(26, 24), Item(1042).At(21, 23))
            .OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(120)))
            .OnKills(3, r => r.Spawn(Monster(76).At(15, 14), Monster(76).At(22, 14)))
            .OnKills(4, r => r.Spawn(Monster(76).At(24, 13)))
            .OnKills(5, r => r.Spawn(Monster(89).At(23, 10)))
            .OnKills(6, r => r.Spawn(Monster(89).At(18, 11)))
            .OnKills(7, r => r.Spawn(Monster(135).At(13, 20)))
            .OnKills(8, r => r.Spawn(Monster(70).At(24, 18)))
            .OnCleared(r => r
                .StopRoomClock()
                .OpenDoor(room8To7)
                .AddTime(TimeSpan.FromSeconds(150))
                .Say(Game18NConstString.QuickMissionComplete));

        room9.Spawn(Monster(133).At(24, 19), Monster(133).At(24, 17).Bonus(), Monster(133).At(20, 14))
            .OnKills(3, r => r.Spawn(Monster(76).At(22, 14), Monster(76).At(24, 14)))
            .OnKills(4, r => r.Spawn(Monster(76).At(24, 13)))
            .OnKills(5, r => r.Spawn(Monster(89).At(24, 10)))
            .OnKills(6, r => r.Spawn(Monster(89).At(12, 14)))
            .OnKills(7, r => r.Spawn(Monster(135).At(13, 20)))
            .OnKills(8, r => r.Spawn(Monster(70).At(24, 18)))
            .OnCleared(r => r
                .OpenDoor(room9To6, room9To10)
                .AddTime(TimeSpan.FromSeconds(120))
                .Say(Game18NConstString.QuickMissionComplete));

        room10.Spawn(Monster(133).At(25, 12), Monster(133).At(23, 10).Bonus(), Monster(133).At(20, 14))
            .OnKills(1, r => r.Spawn(Monster(76).At(24, 18)))
            .OnKills(3, r => r.Spawn(Monster(76).At(25, 19)))
            .OnKills(4, r => r.Spawn(Monster(135).At(24, 20)))
            .OnKills(5, r => r.Spawn(Monster(70).At(23, 16), Monster(135).At(24, 16)))
            .OnKills(6, r => r.Spawn(Monster(77).At(22, 16)))
            .OnCleared(r => r
                .OpenDoor(room10To9)
                .AddTime(TimeSpan.FromSeconds(120))
                .Say(Game18NConstString.QuickMissionComplete));

        room11.Spawn(Monster(133).At(24, 17), Monster(133).At(20, 14), Monster(133).At(14, 19).Bonus())
            .OnKills(3, r => r.Spawn(Monster(76).At(15, 14), Monster(76).At(22, 13)))
            .OnKills(4, r => r.Spawn(Monster(76).At(24, 13)))
            .OnKills(5, r => r.Spawn(Monster(89).At(12, 20)))
            .OnKills(6, r => r.Spawn(Monster(89).At(18, 13)))
            .OnKills(7, r => r.Spawn(Monster(135).At(16, 24)))
            .OnKills(8, r => r.Spawn(Monster(70).At(24, 18)))
            .OnCleared(r => r
                .OpenDoor(room11To5, room11To12)
                .AddTime(TimeSpan.FromSeconds(120))
                .Say(Game18NConstString.QuickMissionComplete));

        room12.Spawn(Monster(133).At(23, 14), Monster(133).At(23, 11), Monster(133).At(15, 13).Bonus())
            .OnKills(1, r => r.Spawn(Monster(76).At(12, 18)))
            .OnKills(3, r => r.Spawn(Monster(76).At(12, 19)))
            .OnKills(4, r => r.Spawn(Monster(135).At(24, 20)))
            .OnKills(5, r => r.Spawn(Monster(70).At(12, 14), Monster(135).At(24, 16)))
            .OnKills(6, r => r.Spawn(Monster(77).At(17, 14)))
            .OnCleared(r => r
                .OpenDoor(room12To11, room12To13)
                .AddTime(TimeSpan.FromSeconds(20))
                .Say(Game18NConstString.QuickMissionComplete));

        OnAllCleared([room3, room4, room7, room8, room9, room10], r => r
            .OpenDoor(room5To11)
            .Say(Game18NConstString.QuickMissionComplete)
            .Say(Game18NConstString.NewGoal));

        room13.OnEnter(r => r
            .Dialog(6166)
            .Say(Game18NConstString.NewGoal));
        room13.Sculpture(new(24, 15), 1048, 1049).OnUse(r => r
            .Say(Game18NConstString.ObjectHasBeenMoved)
            .Succeed());
    }
}

return new TimeSpace41();
