public class TimeSpace31 : TimeSpaceScript
{
    public TimeSpace31() : base(31, LanguageKey.TIMESPACE_31_TITLE)
    {
        Levels(41, 99);
        Start(11, 11);
        Requires(1012, 4);
        Lives(2);
        ProtectNpc();
        Clock(TimeSpan.FromSeconds(300));
        Draw(712, 1);
        Draw(1028, 2);
        Special(802, 1);
        Reward(2134, 1);
        Reward(1087, 1);
        Reputation(410);

        var room1 = Room(4202, 0, 8);
        var room2 = Room(4205, 1, 8);
        var room3 = Room(4209, 2, 8);
        var room4 = Room(4207, 2, 9);
        var room5 = Room(4205, 3, 9);
        var room6 = Room(4205, 4, 9);
        var room7 = Room(4205, 5, 9);

        room1.Connect(new(28, 15), room2, new(1, 15), locked: false, backLocked: true);
        var (room2ToRoom3, _) = room2.Connect(new(28, 15), room3, new(1, 15));
        var (room3ToRoom4, _) = room3.Connect(new(14, 28), room4, new(14, 1));
        var (room4ToRoom5, _) = room4.Connect(new(28, 15), room5, new(1, 15));
        var (room5ToRoom6, _) = room5.Connect(new(28, 15), room6, new(1, 15));
        var (room6ToRoom7, _) = room6.Connect(new(28, 15), room7, new(1, 15));
        var room7Exit = room7.Exit(new(28, 15));

        room1.OnEnter(r => r
                .SayToRoom(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.Spawn(Monster(329).At(17, 13).FallsAt(70).Bonus());
        room2.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_SURPRISE_ATTACK))
            .OnCleared(r => r
                .Unlock(room2ToRoom3)
                .SayToRoom(Game18NConstString.ADoorHasOpened)
                .Dialog(6139));

        room3.OnEnter(r => r.Dialog(6140))
            .OnDialogClosed(6140, r => r
                .Spawn(Monster(315).At(16, 13).FallsAt(50).Bonus())
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(room3ToRoom4)
                .SayToRoom(Game18NConstString.ADoorHasOpened)
                .SayToRoom(Game18NConstString.QuickMissionComplete));

        room4.OnEnter(r => r.Dialog(6141))
            .OnDialogClosed(6141, r => r
                .Spawn(Monster(315).At(13, 15).FallsAt(30))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(room4ToRoom5)
                .SayToRoom(Game18NConstString.ADoorHasOpened)
                .SayToRoom(Game18NConstString.QuickMissionComplete));

        room5.Spawn(
            Monster(67).At(20, 11),
            Monster(67).At(15, 8).Bonus().OnDeath(r => r
                .Spawn(
                    Monster(67).At(11, 18).OnDeath(r => r.Spawn(Monster(143).At(15, 10))),
                    Monster(67).At(15, 21).Bonus().OnDeath(r => r.Spawn(Monster(143).At(14, 19))),
                    Monster(67).At(18, 18).OnDeath(r => r.Spawn(Monster(143).At(14, 14))))),
            Monster(67).At(10, 12));
        room5.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_MONSTERS_ATTACK))
            .OnCleared(r => r
                .Unlock(room5ToRoom6)
                .SayToRoom(Game18NConstString.ADoorHasOpened)
                .SayToRoom(Game18NConstString.QuickMissionComplete));

        room6.Spawn(
            Monster(67).At(14, 12).OnDeath(r => r
                .Spawn(
                    Monster(67).At(14, 8).OnDeath(r => r
                        .Spawn(Monster(84).At(19, 19).OnDeath(r => r.Spawn(Monster(84).At(18, 11))))))),
            Monster(67).At(14, 20).Bonus().OnDeath(r => r.Spawn(Monster(67).At(12, 19).Bonus())),
            Monster(67).At(14, 4).OnDeath(r => r
                .Spawn(Monster(67).At(13, 25).OnDeath(r => r.Spawn(Monster(84).At(21, 15))))));
        room6.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_SURPRISE_ATTACK))
            .OnCleared(r => r
                .Unlock(room6ToRoom7)
                .SayToRoom(Game18NConstString.ADoorHasOpened)
                .Dialog(6142));

        room7.Spawn(Npc(307).At(14, 15), Npc(315).At(7, 11));
        room7.OnEnter(r => r.Dialog(6143))
            .OnDialogClosed(6143, r => r
                .Spawn(
                    Monster(137).At(19, 16),
                    Monster(137).At(17, 20).OnDeath(r => r.Spawn(Monster(144).At(19, 8))),
                    Monster(137).At(17, 11),
                    Monster(137).At(14, 21).OnDeath(r => r
                        .Spawn(
                            Monster(144).At(21, 12),
                            Monster(144).At(19, 22).OnDeath(r => r
                                .Spawn(
                                    Monster(61).At(16, 18).OnDeath(r => r
                                        .Spawn(Monster(61).At(12, 17).OnDeath(r => r.Spawn(Monster(61).At(11, 13))))),
                                    Monster(61).At(17, 14).OnDeath(r => r.Spawn(Monster(61).At(14, 12))))),
                            Monster(144).At(20, 18))),
                    Monster(137).At(13, 10),
                    Monster(137).At(9, 20),
                    Monster(137).At(9, 11),
                    Monster(137).At(8, 15).Bonus()))
            .OnCleared(r => r
                .Unlock(room7Exit)
                .SayToRoom(Game18NConstString.ADoorHasOpened)
                .Dialog(6144));
    }
}

return new TimeSpace31();
