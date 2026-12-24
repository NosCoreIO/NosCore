public class TimeSpace3 : TimeSpaceScript
{
    public TimeSpace3() : base(3, LanguageKey.TIMESPACE_3_TITLE)
    {
        Levels(10, 99);
        Start(11, 11);
        Requires(1012, 1);
        Lives(3);
        Clock(TimeSpan.FromSeconds(400));
        Draw(205, 1);
        Draw(207, 1);
        Draw(208, 1);
        Draw(209, 1);
        Draw(210, 1);
        Special(203, 1);
        Reward(10, 1);
        Reputation(100);

        var room1 = Room(4100, 3, 7);
        var room2 = Room(4113, 3, 8);
        var room3 = Room(4113, 4, 8);
        var room4 = Room(4106, 4, 9);
        var room5 = Room(4106, 3, 9);
        var room6 = Room(4104, 2, 9);
        var room7 = Room(4110, 2, 10);
        var room8 = Room(4110, 1, 10);
        var room9 = Room(4103, 1, 9);
        var room10 = Room(4104, 2, 8);
        var room11 = Room(4103, 1, 8);

        room1.Connect(new(14, 28), room2, new(14, 1), locked: false);
        var (room2ToRoom3, _) = room2.Connect(new(28, 15), room3, new(1, 15));
        var (room2ToRoom10, _) = room2.Connect(new(1, 15), room10, new(28, 15));
        room3.Connect(new(14, 28), room4, new(14, 1), locked: false, backLocked: true);
        var (room4ToRoom5, _) = room4.Connect(new(1, 15), room5, new(28, 15), backLocked: false);
        room5.Connect(new(1, 15), room6, new(28, 15), locked: false, backLocked: true);
        var (room6ToRoom7, _) = room6.Connect(new(14, 28), room7, new(14, 1));
        var (room7ToRoom8, _) = room7.Connect(new(1, 15), room8, new(28, 15));
        var (room8ToRoom9, _) = room8.Connect(new(14, 1), room9, new(14, 28));
        var (_, room11ToRoom9) = room9.Connect(new(14, 1), room11, new(14, 28));
        var room9Exit = room9.Exit(new(1, 15));
        var (room10ToRoom11, _) = room10.Connect(new(1, 15), room11, new(28, 15));

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        var room2Keys = room2.KeysAnywhere(1057, 2);
        var (eastKey, westKey) = (room2Keys[0], room2Keys[1]);
        eastKey.OnUse(r => r
            .Remove(westKey)
            .Unlock(room2ToRoom3)
            .Say(Game18NConstString.DoorOpenedSomewhere)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.FindKey));
        westKey.OnUse(r => r
            .Remove(eastKey)
            .Unlock(room2ToRoom10)
            .Say(Game18NConstString.DoorOpenedSomewhere)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.FindKey));
        room2.OnEnter(r => r.Dialog(6012));

        room4.Spawn(
            Monster(54).At(13, 9).OnDeath(r => r.Spawn(Monster(54).At(12, 20))),
            Monster(54).At(11, 10).OnDeath(r => r.Spawn(Monster(54).At(8, 14))));
        room4.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_WATCH_OUT_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(room4ToRoom5)
                .Say(LanguageKey.TIMESPACE_ALL_MONSTERS_DEFEATED));

        room6.Spawn(
            Monster(9).At(23, 18),
            Monster(54).At(13, 10).Bonus(),
            Monster(9).At(12, 13).OnDeath(r => r.Spawn(Monster(9).At(18, 12), Monster(54).At(19, 10))));
        room6.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_WATCH_OUT_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(room6ToRoom7)
                .AddTime(TimeSpan.FromSeconds(70))
                .Say(LanguageKey.TIMESPACE_ALL_MONSTERS_DEFEATED));

        room7.Spawn(
            Monster(54).At(12, 10),
            Monster(54).At(8, 15).Bonus().OnDeath(r => r
                .Spawn(
                    Monster(54).At(19, 17).OnDeath(r => r
                        .Spawn(
                            Monster(54).At(19, 11).OnDeath(r => r
                                .Spawn(Monster(129).At(10, 12).OnDeath(r => r.Spawn(Monster(129).At(11, 18))))))))));
        room7.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_ENEMIES_IN_SIGHT))
            .OnCleared(r => r
                .OpenDoor(room7ToRoom8)
                .Say(LanguageKey.TIMESPACE_ALL_MONSTERS_DEFEATED));

        room8.Spawn(
            Monster(54).At(21, 20).OnDeath(r => r
                .Spawn(Monster(129).At(18, 19).OnDeath(r => r.Spawn(Monster(54).At(18, 23))))),
            Monster(54).At(9, 15).Bonus());
        room8.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_WATCH_OUT_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(room8ToRoom9)
                .AddTime(TimeSpan.FromSeconds(60))
                .Say(LanguageKey.TIMESPACE_ALL_MONSTERS_DEFEATED));

        var room9Keys = room9.KeysAnywhere(1057, 2);
        var (exitKey, trapKey) = (room9Keys[0], room9Keys[1]);
        exitKey.OnUse(r => r
            .Remove(trapKey)
            .Unlock(room9Exit)
            .Say(Game18NConstString.DoorOpenedSomewhere)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.FindKey)
            .Say(LanguageKey.TIMESPACE_CHOOSE_A_KEY));
        trapKey.OnUse(r => r
            .Remove(exitKey)
            .Say(Game18NConstString.DoorOpenedSomewhere)
            .Say(Game18NConstString.FindKey)
            .Spawn(
                Monster(54).At(17, 11),
                Monster(54).At(13, 19).OnDeath(r => r
                    .Spawn(
                        Monster(129).At(21, 19).OnDeath(r => r
                            .Spawn(Monster(54).At(13, 10).OnDeath(r => r.Spawn(Monster(129).At(15, 22))))))))
            .Objective(LanguageKey.TIMESPACE_GOAL_WATCH_OUT_ENEMIES));
        room9.OnEnter(r => r.Say(LanguageKey.TIMESPACE_CHOOSE_A_KEY))
            .OnCleared(r => r
                .OpenDoor(room9Exit)
                .Say(LanguageKey.TIMESPACE_SWEET_SCENT_PURE_GLOW));

        room10.Spawn(
            Monster(54).At(18, 9).OnDeath(r => r
                .Spawn(
                    Monster(54).At(20, 20).OnDeath(r => r
                        .Spawn(
                            Monster(96).At(9, 19).OnDeath(r => r
                                .Spawn(Monster(96).At(10, 11).OnDeath(r => r.Spawn(Monster(129).At(10, 16))))))))));
        room10.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_WATCH_OUT_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(room10ToRoom11)
                .Say(LanguageKey.TIMESPACE_ALL_MONSTERS_DEFEATED));

        room11.Spawn(
            Monster(129).At(17, 19).OnDeath(r => r
                .Spawn(Monster(129).At(20, 21).OnDeath(r => r.Spawn(Monster(129).At(16, 11))))),
            Monster(129).At(6, 18));
        room11.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_ENEMIES_IN_SIGHT))
            .OnCleared(r => r
                .OpenDoor(room11ToRoom9)
                .AddTime(TimeSpan.FromSeconds(100))
                .Say(LanguageKey.TIMESPACE_ALL_MONSTERS_DEFEATED));
    }
}

return new TimeSpace3();
