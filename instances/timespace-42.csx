public class TimeSpace42 : TimeSpaceScript
{
    public TimeSpace42() : base(42, LanguageKey.TIMESPACE_42_TITLE)
    {
        Levels(52, 99);
        Start(16, 12);
        Requires(1012, 5);
        Lives(2);
        Clock(TimeSpan.FromSeconds(240));
        Objective(ObjectiveKind.UseObject, 1048, 1);
        Special(1031, 8);
        Reward(2003, 2);
        Reward(1087, 1);
        Reputation(520);

        var room1 = Room(4303, 4, 0);
        var room2 = Room(4306, 4, 1);
        var room3 = Room(4307, 4, 2);
        var room4 = Room(4309, 5, 2);
        var room5 = Room(4306, 5, 3);
        var room6 = Room(4312, 5, 4);
        var room7 = Room(4309, 6, 4);
        var room8 = Room(4312, 6, 5);
        var room9 = Room(4309, 7, 5);
        var room10 = Room(4306, 7, 6);
        var room11 = Room(4301, 7, 7);
        var room12 = Room(4301, 5, 5);
        var room13 = Room(4301, 6, 6);

        room1.Portal(new(24, 36), room2, new(24, 3), locked: false);

        room2.Portal(new(24, 3), room1, new(24, 36), locked: false);
        room2.Portal(new(24, 36), room3, new(24, 3), locked: false);

        var room3To2 = room3.Portal(new(24, 3), room2, new(24, 36));
        var room3To4 = room3.Portal(new(46, 18), room4, new(2, 20));

        room4.Portal(new(24, 36), room5, new(24, 3), locked: false);
        room4.Portal(new(2, 20), room3, new(46, 18), locked: false);

        var room5To4 = room5.Portal(new(24, 3), room4, new(24, 36));
        var room5To6 = room5.Portal(new(24, 36), room6, new(24, 3));

        room6.Portal(new(24, 3), room5, new(24, 36), locked: false);
        room6.Portal(new(46, 18), room7, new(2, 20), locked: false);
        room6.Portal(new(24, 36), room12, new(24, 3), locked: false);

        var room7To8 = room7.Portal(new(24, 36), room8, new(24, 3));
        var room7To6 = room7.Portal(new(2, 20), room6, new(46, 18));

        room8.Portal(new(24, 3), room7, new(24, 36), locked: false);
        room8.Portal(new(46, 18), room9, new(2, 20), locked: false);
        var room8To13 = room8.Portal(new(24, 36), room13, new(24, 3));

        var room9To10 = room9.Portal(new(24, 36), room10, new(24, 3));
        var room9To8 = room9.Portal(new(2, 20), room8, new(46, 18));

        var room10To9 = room10.Portal(new(24, 3), room9, new(24, 36));
        var room10To11 = room10.Portal(new(24, 36), room11, new(24, 3));

        var room11To10 = room11.Portal(new(24, 3), room10, new(24, 36));

        var room12To6 = room12.Portal(new(24, 3), room6, new(24, 36));

        room13.Portal(new(24, 3), room8, new(24, 36), locked: false);

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.OnEnter(r => r
            .Dialog(6168)
            .Say(Game18NConstString.NewGoal));

        room3.Spawn(Monster(104).At(24, 16), Monster(76).At(17, 14), Monster(104).At(17, 13).Bonus(), Monster(76).At(12, 16))
            .OnKills(1, r => r.Spawn(Monster(104).At(22, 18)))
            .OnKills(3, r => r.Spawn(Monster(76).At(24, 17)))
            .OnKills(4, r => r.Spawn(Monster(104).At(24, 13)))
            .OnKills(6, r => r.Spawn(Monster(71).At(14, 19), Monster(80).At(18, 13)))
            .OnKills(7, r => r.Spawn(Monster(80).At(24, 12)))
            .OnKills(10, r => r.Spawn(Monster(71).At(24, 19)))
            .OnCleared(r => r
                .OpenDoor(room3To2, room3To4)
                .Say(Game18NConstString.QuickMissionComplete));

        room5.Spawn(Monster(104).At(24, 16).Bonus(), Monster(104).At(15, 14), Monster(76).At(14, 16), Monster(76).At(12, 16))
            .OnKills(1, r => r.Spawn(Monster(104).At(22, 18)))
            .OnKills(3, r => r.Spawn(Monster(76).At(24, 15)))
            .OnKills(4, r => r.Spawn(Monster(104).At(24, 11)))
            .OnKills(6, r => r.Spawn(Monster(71).At(14, 19), Monster(80).At(18, 13)))
            .OnKills(7, r => r.Spawn(Monster(80).At(24, 12)))
            .OnKills(10, r => r.Spawn(Monster(71).At(24, 19)))
            .OnCleared(r => r
                .OpenDoor(room5To4, room5To6)
                .Say(Game18NConstString.QuickMissionComplete));

        room7.Spawn(Monster(76).At(17, 15), Monster(76).At(12, 16).Bonus())
            .OnKills(1, r => r.Spawn(Monster(104).At(23, 18), Monster(104).At(24, 16)))
            .OnKills(2, r => r.Spawn(Monster(104).At(17, 13)))
            .OnKills(3, r => r.Spawn(Monster(76).At(24, 17)))
            .OnKills(4, r => r.Spawn(Monster(104).At(11, 18)))
            .OnCleared(r => r
                .OpenDoor(room7To8, room7To6)
                .Say(Game18NConstString.QuickMissionComplete));

        room9.Spawn(Monster(104).At(24, 17), Monster(76).At(17, 15), Monster(104).At(17, 13), Monster(76).At(12, 16).Bonus())
            .OnKills(1, r => r.Spawn(Monster(104).At(22, 18)))
            .OnKills(3, r => r.Spawn(Monster(76).At(24, 16)))
            .OnKills(4, r => r.Spawn(Monster(104).At(11, 17)))
            .OnKills(6, r => r.Spawn(Monster(71).At(14, 19), Monster(80).At(18, 13)))
            .OnKills(7, r => r.Spawn(Monster(80).At(24, 13)))
            .OnKills(10, r => r.Spawn(Monster(71).At(24, 19)))
            .OnCleared(r => r
                .OpenDoor(room9To10, room9To8)
                .AddTime(TimeSpan.FromSeconds(150))
                .Say(Game18NConstString.QuickMissionComplete));

        room10.Spawn(Monster(104).At(24, 15), Monster(76).At(12, 16).Bonus())
            .OnKills(1, r => r.Spawn(Monster(104).At(23, 18)))
            .OnKills(2, r => r.Spawn(Monster(80).At(18, 14)))
            .OnKills(3, r => r.Spawn(Monster(76).At(24, 16)))
            .OnKills(4, r => r.Spawn(Monster(104).At(15, 12)))
            .OnKills(6, r => r.Spawn(Monster(71).At(14, 19), Monster(80).At(24, 12)))
            .OnKills(8, r => r.Spawn(Monster(71).At(24, 19)))
            .OnCleared(r => r
                .OpenDoor(room10To9, room10To11)
                .Say(Game18NConstString.QuickMissionComplete));

        room11.Spawn(Monster(104).At(24, 15), Monster(76).At(18, 14), Monster(104).At(17, 13).Bonus(), Monster(76).At(12, 16))
            .Spawn(Item(1042).At(33, 23))
            .OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(100)))
            .OnKills(1, r => r.Spawn(Monster(104).At(22, 18)))
            .OnKills(3, r => r.Spawn(Monster(76).At(24, 16)))
            .OnKills(4, r => r.Spawn(Monster(104).At(16, 12)))
            .OnKills(6, r => r.Spawn(Monster(71).At(14, 19), Monster(80).At(18, 12)))
            .OnKills(7, r => r.Spawn(Monster(80).At(24, 12)))
            .OnKills(10, r => r.Spawn(Monster(71).At(23, 19)))
            .OnCleared(r => r
                .StopRoomClock()
                .OpenDoor(room11To10)
                .AddTime(TimeSpan.FromSeconds(150))
                .Say(Game18NConstString.QuickMissionComplete));

        room12.Spawn(Monster(104).At(24, 17), Monster(104).At(17, 13), Monster(76).At(12, 16).Bonus())
            .Spawn(Item(1042).At(29, 24))
            .OnKills(1, r => r.Spawn(Monster(104).At(23, 18)))
            .OnKills(2, r => r.Spawn(Monster(76).At(17, 14)))
            .OnKills(3, r => r.Spawn(Monster(76).At(24, 16)))
            .OnKills(4, r => r.Spawn(Monster(104).At(24, 13)))
            .OnKills(6, r => r.Spawn(Monster(71).At(14, 19), Monster(80).At(18, 12)))
            .OnKills(7, r => r.Spawn(Monster(80).At(24, 12)))
            .OnCleared(r => r
                .OpenDoor(room12To6)
                .AddTime(TimeSpan.FromSeconds(180))
                .Say(Game18NConstString.QuickMissionComplete));

        OnAllCleared([room3, room5, room7], r => r
            .OpenDoor(room8To13)
            .Say(Game18NConstString.QuickMissionComplete)
            .Say(Game18NConstString.NewGoal));

        room13.OnEnter(r => r
            .Dialog(6166)
            .Say(Game18NConstString.NewGoal));
        room13.Sculpture(new(14, 19), 1048, 1049).OnUse(r => r
            .Say(Game18NConstString.ObjectHasBeenMoved)
            .Succeed());
    }
}

return new TimeSpace42();
