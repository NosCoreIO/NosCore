public class TimeSpace39 : TimeSpaceScript
{
    public TimeSpace39() : base(39, LanguageKey.TIMESPACE_39_TITLE)
    {
        Levels(49, 99);
        MonsterLevel(253, 55, maxHp: 2935);
        Start(6, 11);
        Requires(1012, 4);
        Lives(3);
        ProtectNpc();
        Clock(TimeSpan.FromSeconds(600));
        Draw(226, 1);
        Draw(239, 1);
        Draw(240, 1);
        Draw(241, 1);
        Draw(242, 1);
        Special(2036, 15);
        Reward(2127, 1);
        Reward(1087, 1);
        Reputation(735);

        var room1 = Room(4418, 0, 1);
        var room2 = Room(4409, 1, 1);
        var room3 = Room(4409, 2, 1);
        var room4 = Room(4405, 3, 1);
        var room5 = Room(4412, 3, 2);
        var room6 = Room(4403, 3, 3);
        var room7 = Room(4401, 4, 3);
        var room8 = Room(4400, 4, 4);
        var room9 = Room(4401, 3, 4);
        var room10 = Room(4405, 5, 3);
        var room11 = Room(4403, 5, 4);
        var room12 = Room(4404, 6, 4);
        var room13 = Room(4419, 6, 3);
        var room14 = Room(4406, 6, 5);
        var room15 = Room(4408, 5, 5);
        var room16 = Room(4400, 5, 6);
        var room17 = Room(4406, 5, 7);
        var room18 = Room(4418, 4, 7);
        var room19 = Room(4403, 4, 6);
        var room20 = Room(4410, 4, 5);
        var room21 = Room(4400, 3, 6);
        var room22 = Room(4406, 3, 7);
        var room23 = Room(4411, 2, 7);
        var room24 = Room(4418, 1, 7);
        var room25 = Room(4404, 3, 5);
        var room26 = Room(4407, 2, 5);
        var room27 = Room(4401, 2, 4);
        var room28 = Room(4408, 1, 4);
        var room29 = Room(4410, 1, 5);
        var room30 = Room(4407, 1, 6);
        var room31 = Room(4411, 2, 6);
        var room32 = Room(4405, 6, 6);
        var room33 = Room(4407, 6, 7);
        var room34 = Room(4411, 7, 7);
        var room35 = Room(4411, 8, 7);
        var room36 = Room(4409, 9, 7);
        var room37 = Room(4420, 10, 7);
        var room38 = Room(4411, 2, 3);
        var room39 = Room(4411, 1, 3);

        room1.Portal(new(23, 12), room2, new(1, 11), locked: false);

        room2.Portal(new(23, 11), room3, new(1, 11), locked: false);
        room2.Portal(new(1, 11), room1, new(23, 12), locked: false);

        room3.Portal(new(23, 11), room4, new(1, 12), locked: false);
        room3.Portal(new(1, 11), room2, new(23, 11), locked: false);

        var room4To5 = room4.Portal(new(12, 23), room5, new(11, 1));
        var room4To3 = room4.Portal(new(1, 12), room3, new(23, 11));

        room5.Portal(new(11, 1), room4, new(12, 23), locked: false);
        room5.Portal(new(11, 23), room6, new(12, 1), locked: false);

        room6.Portal(new(12, 1), room5, new(11, 23), locked: false);
        room6.Portal(new(23, 12), room7, new(1, 11), locked: false);
        room6.Portal(new(1, 12), room38, new(23, 11), locked: false);

        room7.Portal(new(23, 11), room10, new(1, 12), locked: false);
        room7.Portal(new(12, 23), room8, new(12, 1), locked: false);
        room7.Portal(new(1, 11), room6, new(23, 12), locked: false);

        room8.Portal(new(12, 1), room7, new(12, 23), locked: false);
        room8.Portal(new(23, 12), room11, new(1, 12));
        room8.Portal(new(12, 23), room20, new(12, 1));
        room8.Portal(new(1, 12), room9, new(23, 11), locked: false);

        room9.Portal(new(23, 11), room8, new(1, 12), locked: false);
        room9.Portal(new(12, 23), room25, new(12, 1));
        room9.Portal(new(1, 11), room27, new(23, 11));

        room10.Portal(new(12, 23), room11, new(12, 1), locked: false);
        room10.Portal(new(1, 12), room7, new(23, 11), locked: false);

        room11.Portal(new(12, 1), room10, new(12, 23), locked: false);
        room11.Portal(new(23, 12), room12, new(1, 12), locked: false);
        room11.Portal(new(1, 12), room8, new(23, 12), locked: false);

        room12.Portal(new(12, 1), room13, new(12, 23), locked: false);
        room12.Portal(new(12, 23), room14, new(12, 1), locked: false);
        room12.Portal(new(1, 12), room11, new(23, 12));

        var room13To12 = room13.Portal(new(12, 23), room12, new(12, 1));

        room14.Portal(new(12, 1), room12, new(12, 23), locked: false);
        room14.Portal(new(1, 12), room15, new(23, 12), locked: false);

        room15.Portal(new(23, 12), room14, new(1, 12), locked: false);
        room15.Portal(new(12, 23), room16, new(12, 1), locked: false);

        room16.Portal(new(12, 1), room15, new(12, 23), locked: false);
        var room16To32 = room16.Portal(new(23, 12), room32, new(1, 12));
        room16.Portal(new(12, 23), room17, new(12, 1), locked: false);
        room16.Portal(new(1, 12), room19, new(23, 12), locked: false);

        room17.Portal(new(12, 1), room16, new(12, 23), locked: false);
        room17.Portal(new(1, 12), room18, new(23, 12), locked: false);

        var room18To17 = room18.Portal(new(23, 12), room17, new(1, 12));

        room19.Portal(new(12, 1), room20, new(12, 23), locked: false);
        room19.Portal(new(23, 12), room16, new(1, 12), locked: false);
        room19.Portal(new(1, 12), room21, new(23, 12), locked: false);

        var room20To8 = room20.Portal(new(12, 1), room8, new(12, 23));
        var room20To19 = room20.Portal(new(12, 23), room19, new(12, 1));

        room21.Portal(new(12, 1), room25, new(12, 23), locked: false);
        room21.Portal(new(23, 12), room19, new(1, 12), locked: false);
        room21.Portal(new(12, 23), room22, new(12, 1), locked: false);
        room21.Portal(new(1, 12), room31, new(23, 11));

        room22.Portal(new(12, 1), room21, new(12, 23), locked: false);
        room22.Portal(new(1, 12), room23, new(23, 11), locked: false);

        room23.Portal(new(23, 11), room22, new(1, 12), locked: false);
        room23.Portal(new(1, 11), room24, new(23, 12), locked: false);

        var room24To23 = room24.Portal(new(23, 12), room23, new(1, 11));

        room25.Portal(new(12, 1), room9, new(12, 23), locked: false);
        room25.Portal(new(12, 23), room21, new(12, 1), locked: false);
        room25.Portal(new(1, 12), room26, new(23, 12), locked: false);

        room26.Portal(new(12, 1), room27, new(12, 23), locked: false);
        room26.Portal(new(23, 12), room25, new(1, 12), locked: false);

        room27.Portal(new(23, 11), room9, new(1, 11), locked: false);
        room27.Portal(new(12, 23), room26, new(12, 1), locked: false);
        room27.Portal(new(1, 11), room28, new(23, 12), locked: false);

        room28.Portal(new(23, 12), room27, new(1, 11), locked: false);
        room28.Portal(new(12, 23), room29, new(12, 1), locked: false);

        room29.Portal(new(12, 1), room28, new(12, 23), locked: false);
        room29.Portal(new(12, 23), room30, new(12, 1), locked: false);

        var room30To29 = room30.Portal(new(12, 1), room29, new(12, 23));
        var room30To31 = room30.Portal(new(23, 12), room31, new(1, 11));

        room31.Portal(new(23, 11), room21, new(1, 12), locked: false);
        room31.Portal(new(1, 11), room30, new(23, 12), locked: false);

        room32.Portal(new(12, 23), room33, new(12, 1), locked: false);
        room32.Portal(new(1, 12), room16, new(23, 12), locked: false);

        room33.Portal(new(12, 1), room32, new(12, 23), locked: false);
        room33.Portal(new(23, 12), room34, new(1, 11), locked: false);

        room34.Portal(new(23, 11), room35, new(1, 11), locked: false);
        room34.Portal(new(1, 11), room33, new(23, 12), locked: false);

        var room35To36 = room35.Portal(new(23, 11), room36, new(1, 11));
        room35.Portal(new(1, 11), room34, new(23, 11), locked: false);

        var room36To37 = room36.Portal(new(23, 11), room37, new(1, 12));
        room36.Portal(new(1, 11), room35, new(23, 11), locked: false);

        room37.Portal(new(1, 12), room36, new(23, 11), locked: false);

        room38.Portal(new(23, 11), room6, new(1, 12), locked: false);
        var room38To39 = room38.Portal(new(1, 11), room39, new(23, 11));

        room39.Portal(new(23, 11), room38, new(1, 11), locked: false);
        room39.Exit(new(1, 11), locked: false);

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.Spawn(Npc(319).At(7, 11).Escort())
            .OnEnter(r => r.Dialog(6214));

        room3.OnEnter(r => r.Dialog(6215));

        room4.ClearedAfter(2, 311);
        room4.Spawn(Monster(311).At(16, 12), Monster(311).At(13, 8).Bonus(), Monster(311).At(12, 7), Monster(339).At(11, 12))
            .OnEnter(r => r.Dialog(6216))
            .OnCleared(r => r
                .Dismiss()
                .OpenDoor(room4To5, room4To3)
                .Dialog(6217));

        room6.OnEnter(r => r.Dialog(6218));

        room7.Spawn(Monster(253).At(14, 20).Bonus(), Monster(253).At(18, 14), Monster(253).At(8, 15));

        room9.Spawn(Monster(87).At(14, 10), Monster(253).At(13, 15).Bonus())
            .OnKills(1, r => r.Spawn(Monster(87).At(16, 14)))
            .OnKills(2, r => r.Spawn(Monster(253).At(10, 14), Monster(87).At(10, 18)));

        room11.Spawn(Monster(253).At(13, 7).Bonus(), Monster(253).At(4, 5))
            .OnKills(1, r => r.Spawn(Monster(253).At(11, 14)));

        room13.Spawn(Monster(253).At(16, 16), Monster(253).At(15, 11).Bonus(), Monster(253).At(10, 12))
            .Spawn(Item(1042).At(13, 4), Item(1001).At(11, 4))
            .OnEnter(r => r.Say(LanguageKey.TIMESPACE_NOT_THIS_WAY));
        room13.Lever(new(11, 16)).OnUse(r => r
            .OpenDoor(room13To12)
            .Say(LanguageKey.TIMESPACE_NOT_THIS_WAY));

        room14.Spawn(Monster(87).At(14, 16), Monster(253).At(12, 7).Bonus())
            .OnKills(1, r => r.Spawn(Monster(87).At(7, 9)))
            .OnKills(2, r => r.Spawn(Monster(253).At(10, 14)));

        room16.Spawn(Monster(62).At(15, 4), Monster(62).At(19, 4), Monster(62).At(6, 13).Bonus(), Monster(62).At(3, 10))
            .OnKills(2, r => r.Spawn(Monster(253).At(10, 14)))
            .OnKills(3, r => r.Spawn(Monster(62).At(12, 11), Monster(253).At(13, 8)));

        room17.Spawn(Monster(104).At(13, 7).Bonus(), Monster(104).At(7, 6), Monster(104).At(12, 14))
            .OnKills(1, r => r.Spawn(Monster(132).At(15, 8)))
            .OnKills(3, r => r.Spawn(Monster(132).At(9, 12)))
            .OnKills(4, r => r.Spawn(Monster(253).At(10, 14)))
            .OnKills(5, r => r.Spawn(Monster(253).At(13, 8)));

        room18.Spawn(Monster(254).At(13, 11).Bonus())
            .Spawn(Item(1042).At(5, 11))
            .OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(60)))
            .OnClockOut(r => r
                .OpenDoor(room18To17)
                .Say(LanguageKey.TIMESPACE_TRAPPED_FOREVER)
                .Say(LanguageKey.TIMESPACE_THE_DOOR_OPENED));

        room20.OnEnter(r => r.Say(LanguageKey.TIMESPACE_TRY_YOUR_LUCK_THREE_SEALED_KEYS));
        room20.KeyAt(new(13, 9), 1057).OnUse(r => r
            .Say(Game18NConstString.DoorOpenedSomewhere)
            .OpenDoor(room20To8, room20To19)
            .AddTime(TimeSpan.FromSeconds(120)));

        room21.Spawn(Monster(253).At(15, 21).Bonus(), Monster(253).At(8, 15))
            .OnKills(1, r => r.Spawn(Monster(253).At(15, 11)));

        room22.Spawn(Monster(104).At(13, 6).Bonus(), Monster(104).At(11, 9), Monster(104).At(15, 18))
            .OnKills(1, r => r.Spawn(Monster(132).At(15, 8)))
            .OnKills(3, r => r.Spawn(Monster(132).At(9, 12)))
            .OnKills(4, r => r.Spawn(Monster(253).At(10, 14)))
            .OnKills(5, r => r.Spawn(Monster(253).At(13, 8)));

        room24.Spawn(Monster(62).At(21, 9).Bonus(), Monster(62).At(17, 12))
            .Spawn(Item(1001).At(4, 11), Item(1001).At(4, 10))
            .OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(80)))
            .OnKills(2, r => r.Spawn(Monster(75).At(12, 11), Monster(75).At(14, 15), Monster(132).At(15, 6)))
            .OnKills(4, r => r.Spawn(Monster(132).At(12, 6), Monster(75).At(16, 10)))
            .OnKills(6, r => r.Spawn(Monster(253).At(13, 8)))
            .OnCleared(r => r
                .StopRoomClock()
                .OpenDoor(room24To23)
                .Say(LanguageKey.TIMESPACE_GOAL_IS_IT_A_DEAD_END)
                .AddTime(TimeSpan.FromSeconds(160))
                .Say(LanguageKey.TIMESPACE_SUCCEEDED_EXTRA_SECONDS, 160));

        room26.Spawn(Monster(253).At(20, 16).Bonus(), Monster(253).At(11, 8))
            .OnKills(1, r => r.Spawn(Monster(253).At(15, 11)));

        room27.Spawn(Monster(74).At(9, 4), Monster(74).At(4, 5).Bonus())
            .OnKills(1, r => r.Spawn(Monster(74).At(10, 16)))
            .OnKills(2, r => r.Spawn(Monster(253).At(10, 14)))
            .OnKills(3, r => r.Spawn(Monster(253).At(13, 8)));

        room28.Spawn(Monster(253).At(19, 7), Monster(253).At(11, 9).Bonus())
            .OnKills(1, r => r.Spawn(Monster(253).At(15, 11)));

        room29.Spawn(Monster(62).At(15, 14), Monster(62).At(6, 14), Monster(62).At(15, 8), Monster(62).At(16, 4).Bonus())
            .OnKills(2, r => r.Spawn(Monster(253).At(10, 14)))
            .OnKills(3, r => r.Spawn(Monster(62).At(12, 11), Monster(253).At(13, 8)));

        // The trace only shows room16's east door open the next time it passed; this is the one room in
        // between that opened anything.
        room30.Spawn(Npc(329).At(13, 10))
            .OnEnter(r => r
                .OpenDoor(room30To31, room30To29)
                .Unlock(room16To32)
                .Dialog(6219));

        room31.Spawn(Monster(62).At(21, 18).Bonus(), Monster(62).At(19, 9));

        room33.Spawn(Monster(253).At(10, 12), Monster(253).At(20, 18).Bonus())
            .OnKills(1, r => r.Spawn(Monster(253).At(15, 11)));

        room34.OnEnter(r => r.Dialog(6220));

        room35.Spawn(Monster(253).At(8, 13), Monster(253).At(7, 8).Bonus(), Monster(253).At(6, 13))
            .OnKills(2, r => r.Spawn(Monster(253).At(10, 8), Monster(253).At(13, 13)))
            .OnKills(4, r => r.Spawn(Monster(253).At(15, 8), Monster(253).At(18, 14)))
            .OnKills(5, r => r.Spawn(Monster(253).At(20, 9)));
        room35.Lever(new(13, 10)).OnUse(r => r.OpenDoor(room35To36));

        room36.Spawn(Monster(253).At(7, 8).Bonus(), Monster(253).At(6, 13))
            .Spawn(Item(1042).At(15, 18), Item(1042).At(12, 17))
            .OnKills(1, r => r.Spawn(Monster(253).At(10, 8)))
            .OnKills(2, r => r.Spawn(Monster(253).At(13, 13), Monster(253).At(15, 8)))
            .OnKills(3, r => r.Spawn(Monster(253).At(8, 13)))
            .OnKills(4, r => r.Spawn(Monster(253).At(18, 14)))
            .OnKills(5, r => r.Spawn(Monster(253).At(20, 9)));
        room36.Lever(new(13, 11)).OnUse(r => r.OpenDoor(room36To37));

        // The trace only shows the way to the last room already open on the way back; this lever is the
        // last thing used before it.
        room37.Spawn(Npc(316).At(10, 13))
            .OnEnter(r => r.Dialog(6221));
        room37.Lever(new(19, 14)).OnUse(r => r
            .StartClock(TimeSpan.FromSeconds(600))
            .Unlock(room38To39));

        room38.OnEnter(r =>
        {
            r.Say(LanguageKey.TIMESPACE_BACK_HERE_SOON);
            if (r.IsOpen(room38To39))
            {
                r.Say(Game18NConstString.ADoorHasOpened);
            }
        });

        room39.Spawn(Monster(253).At(16, 16).Bonus(), Monster(253).At(10, 12))
            .Spawn(Item(1042).At(12, 5))
            .OnEnter(r => r.Dialog(6222))
            .OnKills(1, r => r.Spawn(Monster(253).At(15, 11)));
    }
}

return new TimeSpace39();
