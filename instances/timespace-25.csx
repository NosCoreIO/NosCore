public class TimeSpace25 : TimeSpaceScript
{
    public TimeSpace25() : base(25, LanguageKey.TIMESPACE_25_TITLE)
    {
        Levels(35, 99);
        MonsterLevel(316, 40);
        Start(9, 11);
        Requires(1012, 3);
        Lives(1);
        Clock(TimeSpan.FromSeconds(250));
        Draw(518, 1);
        Draw(234, 1);
        Special(2043, 15);
        Reward(2099, 2);
        Reward(1087, 1);
        Reputation(350);

        var room1 = Room(5206, 3, 11);
        var room2 = Room(5206, 3, 10);
        var room3 = Room(5206, 3, 9);
        var room4 = Room(5206, 3, 8);
        var room5 = Room(5206, 3, 7);
        var room6 = Room(5206, 3, 6);

        room1.Connect(new(12, 1), room2, new(12, 23), locked: false, backLocked: true);
        var (room2ToRoom3, _) = room2.Connect(new(12, 1), room3, new(12, 23));
        var (room3ToRoom4, _) = room3.Connect(new(12, 1), room4, new(12, 23));
        var (room4ToRoom5, _) = room4.Connect(new(12, 1), room5, new(12, 23));
        var (room5ToRoom6, _) = room5.Connect(new(12, 1), room6, new(12, 23));
        var room6Exit = room6.Exit(new(12, 1));

        room1.OnEnter(r => r
                .SayToRoom(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.Spawn(
            Monster(118).At(14, 10).OnDeath(r => r.Spawn(Monster(118).At(13, 19))),
            Monster(115).At(11, 22),
            Monster(115).At(9, 15).Bonus().OnDeath(r => r.Spawn(Monster(118).At(14, 15))));
        room2.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_FIGHT_KOVOLTS))
            .OnCleared(r => r
                .Unlock(room2ToRoom3)
                .AddTime(TimeSpan.FromSeconds(60))
                .SayToRoom(Game18NConstString.ADoorHasOpened)
                .SayToRoom(Game18NConstString.QuickMissionComplete));

        room3.Spawn(
            Monster(118).At(15, 18).OnDeath(r => r
                .Spawn(
                    Monster(118).At(12, 12).OnDeath(r => r
                        .Spawn(
                            Monster(121).At(8, 14).Bonus(),
                            Monster(121).At(13, 15).OnDeath(r => r.Spawn(Monster(121).At(9, 10), Monster(121).At(13, 10))))))),
            Monster(118).At(15, 13));
        room3.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_FIGHT_KOVOLTS))
            .OnCleared(r => r
                .Unlock(room3ToRoom4)
                .AddTime(TimeSpan.FromSeconds(80))
                .SayToRoom(Game18NConstString.ADoorHasOpened)
                .SayToRoom(Game18NConstString.QuickMissionComplete));

        room4.Spawn(
            Monster(118).At(12, 16).Bonus().OnDeath(r => r.Spawn(Monster(121).At(14, 18))),
            Monster(118).At(11, 18).OnDeath(r => r
                .Spawn(
                    Monster(118).At(9, 15).OnDeath(r => r
                        .Spawn(
                            Monster(121).At(8, 9).Bonus().OnDeath(r => r
                                .Spawn(Monster(121).At(9, 14).OnDeath(r => r.Spawn(Monster(118).At(14, 16).Bonus())))),
                            Monster(121).At(14, 13).OnDeath(r => r.Spawn(Monster(121).At(16, 12))))))));
        room4.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_FIGHT_KOVOLTS))
            .OnCleared(r => r
                .Unlock(room4ToRoom5)
                .AddTime(TimeSpan.FromSeconds(80))
                .SayToRoom(Game18NConstString.ADoorHasOpened)
                .SayToRoom(Game18NConstString.QuickMissionComplete));

        room5.Spawn(
            Monster(118).At(17, 10).Bonus(),
            Monster(118).At(16, 12).OnDeath(r => r
                .Spawn(
                    Monster(115).At(10, 17),
                    Monster(118).At(12, 15).OnDeath(r => r
                        .Spawn(
                            Monster(115).At(13, 17).OnDeath(r => r.Spawn(Monster(115).At(14, 17))),
                            Monster(115).At(16, 15))))),
            Monster(118).At(10, 11));
        room5.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_FIGHT_KOVOLTS))
            .OnCleared(r => r
                .Unlock(room5ToRoom6)
                .AddTime(TimeSpan.FromSeconds(200))
                .SayToRoom(Game18NConstString.ADoorHasOpened)
                .SayToRoom(Game18NConstString.QuickMissionComplete));

        room6.OnEnter(r => r.Dialog(6123))
            .OnDialogClosed(6123, r => r
                .Spawn(
                    Monster(118).At(16, 10),
                    Monster(316).At(15, 18),
                    Monster(118).At(9, 9),
                    Monster(115).At(8, 11))
                .Objective(LanguageKey.TIMESPACE_GOAL_SURVIVE_VIOLENT_KENKO)
                .StartRoomClock(TimeSpan.FromSeconds(120)))
            .OnClockOut(r => r
                .Dismiss(115, 118, 316)
                .Unlock(room6Exit)
                .SayToRoom(Game18NConstString.ADoorHasOpened)
                .SayToRoom(Game18NConstString.QuickMissionComplete));
    }
}

return new TimeSpace25();
