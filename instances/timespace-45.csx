public class TimeSpace45 : TimeSpaceScript
{
    public TimeSpace45() : base(45, LanguageKey.TIMESPACE_45_TITLE)
    {
        Levels(55, 99);
        Start(11, 10);
        Requires(1012, 5);
        Lives(3);
        Clock(TimeSpan.FromSeconds(2000));
        Objective(ObjectiveKind.KillMonster, 155, 17);
        Special(221, 1);
        Reward(2003, 2);
        Reward(1087, 1);
        Reputation(825);

        var room1 = Room(4400, 4, 0);
        var room2 = Room(4412, 4, 1);
        var room3 = Room(4500, 4, 2);
        var room4 = Room(4500, 4, 3);
        var room5 = Room(4501, 4, 4);
        var room6 = Room(4501, 4, 5);
        var room7 = Room(4502, 4, 6);
        var room8 = Room(4503, 4, 7);

        room1.Portal(new(12, 23), room2, new(11, 1), locked: false);

        room2.Portal(new(11, 1), room1, new(12, 23), locked: false);
        room2.Portal(new(11, 23), room3, new(11, 13), locked: false);

        var room3ToRoom2 = room3.Portal(new(11, 13), room2, new(11, 23));
        var room3ToRoom4 = room3.Portal(new(9, 25), room4, new(11, 13));

        var room4ToRoom3 = room4.Portal(new(11, 13), room3, new(9, 25));
        var room4ToRoom5 = room4.Portal(new(9, 25), room5, new(11, 13));

        var room5ToRoom4 = room5.Portal(new(11, 13), room4, new(9, 25));
        var room5ToRoom6 = room5.Portal(new(9, 25), room6, new(11, 13));

        var room6ToRoom5 = room6.Portal(new(11, 13), room5, new(9, 25));
        var room6ToRoom7 = room6.Portal(new(9, 25), room7, new(11, 13));

        var room7ToRoom6 = room7.Portal(new(11, 13), room6, new(9, 25));
        var room7ToRoom8 = room7.Portal(new(9, 25), room8, new(20, 28));
        room8.Portal(new(20, 28), room7, new(9, 25));

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.OnEnter(r => r
            .Dialog(6223)
            .Say(Game18NConstString.NewGoal));

        void Arena(IRoom room, int talk, IPortal back, IPortal on, bool larger, short targets, params IMonster[] monsters)
        {
            room.ClearedAfter(targets, 155)
                .OnEnter(r => r.Dialog(6224))
                .OnDialogClosed(6224, r => r
                    .Spawn(monsters)
                    .Say(Game18NConstString.NewGoal))
                .OnCleared(r => r
                    .Dismiss()
                    .Unlock(on, back)
                    .Dialog(talk)
                    .Say(Game18NConstString.NewGoal));
            if (larger)
            {
                room.OnKills(2, r => r.Spawn(Monster(154).At(28, 31), Monster(154).At(34, 17)))
                    .OnKills(3, r => r.Spawn(Monster(154).At(28, 27)))
                    .OnKills(4, r => r.Spawn(Monster(154).At(12, 31), Monster(154).At(17, 35)))
                    .OnKills(5, r => r.Spawn(Monster(154).At(6, 26), Monster(154).At(34, 19)))
                    .OnKills(6, r => r.Spawn(Monster(154).At(31, 12)))
                    .OnKills(7, r => r.Spawn(Monster(154).At(16, 6)))
                    .OnKills(8, r => r.Spawn(Monster(154).At(9, 9)));
            }
            else
            {
                room.OnKills(2, r => r.Spawn(Monster(154).At(28, 31), Monster(154).At(34, 17)))
                    .OnKills(4, r => r.Spawn(Monster(154).At(12, 31), Monster(154).At(17, 35)))
                    .OnKills(5, r => r.Spawn(Monster(154).At(6, 26)))
                    .OnKills(6, r => r.Spawn(Monster(154).At(31, 12)));
            }
        }

        Arena(room3, 6225, room3ToRoom2, room3ToRoom4, false, 1,
            Monster(154).At(33, 25), Monster(154).At(26, 9), Monster(154).At(22, 6), Monster(155).At(19, 29));

        Arena(room4, 6226, room4ToRoom3, room4ToRoom5, false, 1,
            Monster(154).At(33, 25), Monster(154).At(26, 9), Monster(154).At(24, 32), Monster(154).At(22, 6),
            Monster(154).At(15, 6), Monster(155).At(19, 29));

        Arena(room5, 6227, room5ToRoom4, room5ToRoom6, true, 1,
            Monster(154).At(33, 25), Monster(154).At(26, 9), Monster(154).At(23, 33), Monster(154).At(22, 6),
            Monster(155).At(19, 29));
        room5.Spawn(Item(1042).At(19, 37), Item(1042).At(21, 37));

        Arena(room6, 6228, room6ToRoom5, room6ToRoom7, true, 2,
            Monster(154).At(33, 25), Monster(154).At(26, 9), Monster(154).At(23, 33), Monster(154).At(22, 6),
            Monster(155).At(29, 20), Monster(155).At(19, 29));

        Arena(room7, 6229, room7ToRoom6, room7ToRoom8, true, 2,
            Monster(154).At(33, 25), Monster(154).At(26, 9), Monster(154).At(23, 33), Monster(154).At(22, 6),
            Monster(155).At(29, 20), Monster(155).At(19, 29));
        room7.Spawn(Item(1042).At(18, 37), Item(1042).At(20, 37), Item(1042).At(21, 37));

        room8.ClearedAfter(10, 155)
            .OnEnter(r => r.Dialog(6230))
            .OnDialogClosed(6230, r => r
                .Spawn(
                    Monster(154).At(31, 27), Monster(154).At(30, 23), Monster(154).At(28, 31), Monster(154).At(23, 23),
                    Monster(154).At(22, 31), Monster(154).At(16, 23), Monster(154).At(15, 32), Monster(154).At(11, 20),
                    Monster(155).At(30, 36), Monster(155).At(30, 20), Monster(155).At(26, 27), Monster(155).At(20, 38),
                    Monster(155).At(20, 19), Monster(155).At(14, 26), Monster(155).At(10, 36), Monster(155).At(7, 14),
                    Monster(155).At(3, 28), Monster(155).At(2, 19))
                .Say(Game18NConstString.NewGoal))
            .OnKills(1, r => r.Spawn(Monster(154).At(9, 28)))
            .OnKills(2, r => r.Spawn(Monster(154).At(8, 24)))
            .OnKills(3, r => r.Spawn(Monster(154).At(22, 28)))
            .OnKills(4, r => r.Spawn(Monster(154).At(18, 27)))
            .OnKills(5, r => r.Spawn(Monster(154).At(26, 21)))
            .OnKills(6, r => r.Spawn(Monster(154).At(31, 17)))
            .OnKills(8, r => r.Spawn(Monster(154).At(30, 28)))
            .OnKills(9, r => r.Spawn(Monster(154).At(21, 34)))
            .OnKills(11, r => r.Spawn(Monster(154).At(16, 31)))
            .OnKills(12, r => r.Spawn(Monster(154).At(12, 31)))
            .OnKills(13, r => r.Spawn(Monster(154).At(8, 27)))
            .OnKills(14, r => r.Spawn(Monster(154).At(6, 23)))
            .OnKills(15, r => r.Spawn(Monster(154).At(7, 19)))
            .OnKills(16, r => r.Spawn(Monster(154).At(10, 17)))
            .OnKills(17, r => r.Spawn(Monster(154).At(13, 18)))
            .OnKills(18, r => r.Spawn(Monster(154).At(12, 24)))
            .OnKills(19, r => r.Spawn(Monster(154).At(19, 23)))
            .OnKills(20, r => r.Spawn(Monster(154).At(23, 26)))
            .OnKills(21, r => r.Spawn(Monster(154).At(27, 26)))
            .OnKills(22, r => r.Spawn(Monster(154).At(26, 30)))
            .OnKills(23, r => r.Spawn(Monster(154).At(23, 34)))
            .OnKills(24, r => r.Spawn(Monster(154).At(19, 30)))
            .OnKills(25, r => r.Spawn(Monster(154).At(23, 20)))
            .OnKills(26, r => r.Spawn(Monster(154).At(16, 20)))
            .OnKills(27, r => r.Spawn(Monster(154).At(13, 29)))
            .OnKills(28, r => r.Spawn(Monster(154).At(32, 30)))
            .OnKills(29, r => r.Spawn(Monster(154).At(32, 25)))
            .OnKills(30, r => r.Spawn(Monster(154).At(14, 22), Monster(154).At(28, 17), Monster(154).At(32, 20)))
            .OnKills(31, r => r.Spawn(Monster(154).At(5, 20), Monster(154).At(9, 22)))
            .OnCleared(r => r
                .Dialog(6231)
                .Dialog(6232)
                .Succeed());
    }
}

return new TimeSpace45();
