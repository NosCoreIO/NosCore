public class TimeSpace4 : TimeSpaceScript
{
    public TimeSpace4() : base(4, LanguageKey.TIMESPACE_4_TITLE)
    {
        Levels(12, 99);
        Start(11, 11);
        Requires(1012, 1);
        Lives(3);
        ProtectNpc();
        Clock(TimeSpan.FromSeconds(250));
        Draw(2024, 1);
        Draw(211, 1);
        Special(2042, 4);
        Reward(2038, 1);
        Reward(5, 1);
        Reputation(120);

        var room1 = Room(4100, 0, 11);
        var room2 = Room(4101, 1, 11);
        var room3 = Room(4100, 2, 11);
        var room4 = Room(4112, 3, 11);
        var room5 = Room(4112, 4, 11);
        var room6 = Room(4100, 5, 11);

        room1.Connect(new(28, 15), room2, new(1, 14), locked: false);
        room2.Connect(new(28, 15), room3, new(1, 15), locked: false, backLocked: true);
        var (room3ToRoom4, _) = room3.Connect(new(28, 15), room4, new(1, 15));
        var (room4ToRoom5, _) = room4.Connect(new(28, 14), room5, new(1, 15));
        var (room5ToRoom6, _) = room5.Connect(new(28, 14), room6, new(1, 15));
        var room6Exit = room6.Exit(new(28, 15));

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.Spawn(Npc(320).At(22, 15).Escort());
        room2.OnEnter(r => r.Dialog(6015).Say(LanguageKey.TIMESPACE_GUARDS_ARRIVING));

        room3.OnEnter(r => r.Dialog(6016))
            .OnDialogClosed(6016, r => r
                .Spawn(
                    Monster(129).At(21, 13),
                    Monster(129).At(10, 11).OnDeath(r => r
                        .Spawn(Monster(129).At(17, 10).Bonus().OnDeath(r => r.Spawn(Monster(129).At(21, 18))))))
                .Objective(LanguageKey.TIMESPACE_GOAL_ENEMY_CREATURES_APPROACHING))
            .OnCleared(r => r
                .OpenDoor(room3ToRoom4)
                .AddTime(TimeSpan.FromSeconds(100))
                .Say(Game18NConstString.QuickMissionComplete));

        room4.Spawn(
            Monster(129).At(10, 19).OnDeath(r => r
                .Spawn(
                    Monster(129).At(10, 17).OnDeath(r => r
                        .Spawn(
                            Monster(129).At(10, 11).OnDeath(r => r
                                .Spawn(Monster(129).At(10, 14).OnDeath(r => r.Spawn(Monster(55).At(13, 7))))))))));
        room4.OnEnter(r => r
                .Objective(LanguageKey.TIMESPACE_GOAL_MORE_MONSTERS_KILL_THEM))
            .OnCleared(r => r
                .OpenDoor(room4ToRoom5)
                .AddTime(TimeSpan.FromSeconds(100))
                .Say(Game18NConstString.QuickMissionComplete));

        room5.LeverOnOneOf([new(23, 21), new(7, 16), new(11, 21)]).OnUse(r => r
            .OpenDoor(room5ToRoom6)
            .AddTime(TimeSpan.FromSeconds(100)));
        room5.OnEnter(r => r.Dialog(6017))
            .OnDialogClosed(6017, r => r
                .Spawn(
                    Monster(129).At(13, 11).OnDeath(r => r
                        .Spawn(
                            Monster(129).At(13, 18).OnDeath(r => r
                                .Spawn(Monster(129).At(13, 14).OnDeath(r => r.Spawn(Monster(55).At(13, 23)))))))));

        room6.LeverOnOneOf([new(14, 5), new(23, 8)]).OnUse(r => r.OpenDoor(room6Exit));
        room6.OnEnter(r => r.Dialog(6019).Say(LanguageKey.TIMESPACE_MORE_KEEP_COMING))
            .OnDialogClosed(6019, r => r
                .Spawn(
                    Monster(129).At(10, 21).OnDeath(r => r
                        .Spawn(
                            Monster(129).At(10, 10).OnDeath(r => r
                                .Spawn(Monster(129).At(12, 7).OnDeath(r => r.Spawn(Monster(55).At(16, 22))))))),
                    Monster(129).At(10, 18)));
    }
}

return new TimeSpace4();
