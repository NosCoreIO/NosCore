public class TimeSpace5 : TimeSpaceScript
{
    public TimeSpace5() : base(5, LanguageKey.TIMESPACE_5_TITLE)
    {
        Levels(14, 99);
        Start(11, 11);
        Requires(1012, 1);
        Lives(3);
        Clock(TimeSpan.FromSeconds(180));
        Draw(11, 1);
        Draw(503, 1);
        Special(2046, 4);
        Reward(2042, 1);
        Reputation(140);

        var room1 = Room(4100, 0, 11);
        var room2 = Room(4101, 1, 11);
        var room3 = Room(4102, 2, 11);
        var room4 = Room(4103, 3, 11);
        var room5 = Room(4104, 4, 11);
        var room6 = Room(4105, 5, 11);

        room1.Connect(new(28, 15), room2, new(1, 14), locked: false);
        room2.Connect(new(28, 15), room3, new(1, 14), locked: false, backLocked: true);
        var (room3ToRoom4, _) = room3.Connect(new(28, 14), room4, new(1, 15), backLocked: false);
        room4.Connect(new(28, 15), room5, new(1, 15), locked: false, backLocked: true);
        var (room5ToRoom6, _) = room5.Connect(new(28, 15), room6, new(1, 14));
        var room6Exit = room6.Exit(new(28, 15));

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.OnEnter(r => r.Dialog(6020));

        room3.Spawn(Monster(129).At(10, 17), Monster(129).At(10, 12));
        room3.OnKills(1, r => r.Spawn(Monster(129).At(14, 9).Bonus()))
            .OnKills(3, r => r.Spawn(Monster(55).At(20, 14)))
            .OnKills(4, r => r.Spawn(Monster(55).At(13, 13)));
        room3.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_WATCH_OUT_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(room3ToRoom4)
                .AddTime(TimeSpan.FromSeconds(80))
                .Say(Game18NConstString.QuickMissionComplete));

        room4.Spawn(Npc(336).At(9, 14));
        room4.OnEnter(r => r.Dialog(6021));

        room5.ClearedAfter(1, 270);
        room5.Spawn(Monster(55).At(13, 21), Monster(270).At(17, 16).FallsAt(50).Bonus());
        room5.OnKills(1, r => r.Spawn(Monster(55).At(13, 16), Monster(55).At(18, 20)));
        room5.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_BOSS_APPROACHING))
            .OnCleared(r => r
                .Dismiss()
                .OpenDoor(room5ToRoom6)
                .AddTime(TimeSpan.FromSeconds(60))
                .Dialog(6023));

        room6.ClearedAfter(1, 270);
        room6.Spawn(Npc(320).At(10, 9), Npc(320).At(9, 17), Npc(320).At(7, 12));
        room6.OnEnter(r => r.Dialog(6024))
            .OnDialogClosed(6024, r => r
                .Spawn(
                    Monster(55).At(22, 22),
                    Monster(55).At(20, 14),
                    Monster(270).At(17, 14).Bonus())
                .Objective(LanguageKey.TIMESPACE_GOAL_BOSS_APPEARED))
            .OnCleared(r => r
                .Dismiss()
                .OpenDoor(room6Exit)
                .AddTime(TimeSpan.FromSeconds(30))
                .Dialog(6025));
        room6.OnKills(1, r => r.Spawn(Monster(55).At(19, 19)));
    }
}

return new TimeSpace5();
