public class TimeSpace29 : TimeSpaceScript
{
    public TimeSpace29() : base(29, LanguageKey.TIMESPACE_29_TITLE)
    {
        Levels(39, 99);
        MonsterLevel(145, 40);
        MonsterLevel(151, 40);
        Start(11, 11);
        Requires(1012, 3);
        Lives(3);
        KillAllMonsters();
        Clock(TimeSpan.FromSeconds(210));
        Draw(2047, 5);
        Draw(2039, 5);
        Special(2127, 20);
        Reward(2131, 2);
        Reward(1087, 1);
        Reputation(390);

        var room1 = Room(4202, 0, 7);
        var room2 = Room(4205, 1, 7);
        var room3 = Room(2100, 2, 7);
        var room4 = Room(2100, 3, 7);
        var room5 = Room(2100, 4, 7);

        room1.Connect(new(28, 15), room2, new(1, 15), locked: false);
        room2.Connect(new(28, 15), room3, new(9, 36), locked: false, backLocked: true);
        var (room3ToRoom4, _) = room3.Connect(new(58, 37), room4, new(9, 36));
        var (room4ToRoom5, _) = room4.Connect(new(58, 37), room5, new(9, 36));

        var room3Wave = new[]
        {
            Monster(145).At(27, 19),
            Monster(151).At(29, 42),
            Monster(151).At(29, 45),
            Monster(119).At(37, 52),
            Monster(116).At(38, 31),
        };

        room1.OnEnter(r => r
                .SayToRoom(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.OnEnter(r => r.SayToRoom(LanguageKey.TIMESPACE_HOUR_OF_WAR));

        room3.Spawn(
            Npc(310).At(45, 37),
            Npc(310).At(45, 30),
            Npc(310).At(44, 43),
            Npc(310).At(43, 23),
            Npc(311).At(40, 39),
            Npc(311).At(40, 33),
            Npc(312).At(38, 42),
            Npc(312).At(36, 28),
            Npc(312).At(35, 48),
            Npc(312).At(35, 34),
            Npc(310).At(34, 26),
            Npc(311).At(34, 19),
            Npc(311).At(33, 41),
            Npc(311).At(32, 47),
            Npc(311).At(30, 37),
            Npc(311).At(30, 23),
            Npc(311).At(29, 33),
            Npc(311).At(28, 27),
            Npc(311).At(23, 47),
            Npc(312).At(21, 35));
        room3.OnEnter(r => r
                .Dialog(6131)
                .SayToRoom(Game18NConstString.EnemiesReinforcements))
            .OnDialogClosed(6131, r => r
                .Spawn(Monster(151).At(37, 36).Level(43))
                .Objective(LanguageKey.TIMESPACE_GOAL_HELP_NOSVILLE_ALLIANCE)
                .StartRoomClock(TimeSpan.FromSeconds(180))
                .Spawn(room3Wave)
                .After(TimeSpan.FromSeconds(30), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(room3Wave))
                .After(TimeSpan.FromSeconds(60), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(room3Wave))
                .After(TimeSpan.FromSeconds(90), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(room3Wave))
                .After(TimeSpan.FromSeconds(120), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(room3Wave))
                .After(TimeSpan.FromSeconds(150), r => r
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(room3Wave)))
            .OnClockOut(r => r
                .Dismiss(116, 119, 145, 151)
                .Unlock(room3ToRoom4)
                .AddTime(TimeSpan.FromSeconds(180))
                .SayToRoom(Game18NConstString.ADoorHasOpened)
                .Dialog(6132));

        room4.Spawn(
            Npc(311).At(27, 45),
            Npc(311).At(27, 40),
            Npc(311).At(27, 30),
            Npc(311).At(27, 23),
            Npc(311).At(26, 34),
            Npc(312).At(23, 24),
            Npc(310).At(23, 22),
            Npc(312).At(22, 51),
            Npc(312).At(22, 48),
            Npc(312).At(22, 44),
            Npc(312).At(22, 40),
            Npc(310).At(22, 36),
            Npc(310).At(22, 32),
            Npc(310).At(22, 27),
            Npc(310).At(22, 18));
        room4.OnEnter(r => r.Dialog(6133))
            .OnDialogClosed(6133, r => r
                .Spawn(
                    Monster(119).At(48, 27).Bonus(),
                    Monster(119).At(48, 21).Bonus(),
                    Monster(122).At(43, 24),
                    Monster(122).At(42, 38),
                    Monster(116).At(37, 28).OnDeath(r => r
                        .Spawn(
                            Monster(116).At(36, 52),
                            Monster(116).At(37, 16),
                            Monster(116).At(37, 22).OnDeath(r => r
                                .Spawn(
                                    Monster(122).At(43, 31),
                                    Monster(122).At(43, 45),
                                    Monster(119).At(47, 43).OnDeath(r => r
                                        .Spawn(Monster(119).At(48, 36), Monster(119).At(48, 49).Bonus())))))),
                    Monster(116).At(36, 47),
                    Monster(116).At(36, 42),
                    Monster(116).At(36, 34))
                .Objective(LanguageKey.TIMESPACE_GOAL_DESTROY_KOVOLT_ALLIANCE))
            .OnCleared(r => r
                .Unlock(room4ToRoom5)
                .AddTime(TimeSpan.FromSeconds(240))
                .SayToRoom(Game18NConstString.ADoorHasOpened)
                .Dialog(6134));

        room5.Spawn(
            Npc(311).At(24, 45),
            Npc(311).At(24, 39),
            Npc(311).At(24, 28),
            Npc(311).At(24, 23),
            Npc(311).At(23, 34),
            Npc(310).At(18, 47),
            Npc(310).At(18, 38),
            Npc(310).At(18, 29),
            Npc(310).At(18, 23));
        room5.OnEnter(r => r.Dialog(6135))
            .OnDialogClosed(6135, r => r
                .Spawn(
                    Monster(121).At(39, 43),
                    Monster(121).At(37, 55).Bonus().OnDeath(r => r
                        .Spawn(
                            Monster(121).At(40, 34),
                            Monster(121).At(40, 48),
                            Monster(122).At(40, 57),
                            Monster(121).At(41, 17))),
                    Monster(116).At(36, 27).OnDeath(r => r
                        .Spawn(
                            Monster(119).At(45, 35),
                            Monster(119).At(45, 42).Bonus().OnDeath(r => r
                                .Spawn(
                                    Monster(122).At(49, 53),
                                    Monster(122).At(51, 31),
                                    Monster(122).At(51, 46))),
                            Monster(119).At(45, 50).Bonus(),
                            Monster(122).At(49, 21))),
                    Monster(116).At(36, 23).Bonus().OnDeath(r => r
                        .Spawn(
                            Monster(121).At(42, 23),
                            Monster(121).At(42, 28),
                            Monster(122).At(43, 14),
                            Monster(119).At(44, 28),
                            Monster(119).At(45, 21))),
                    Monster(116).At(35, 45),
                    Monster(116).At(35, 34).Bonus(),
                    Monster(116).At(34, 51),
                    Monster(122).At(34, 14).Bonus())
                .Objective(LanguageKey.TIMESPACE_GOAL_DESTROY_KOVOLT_ALLIANCE))
            .OnCleared(r => r
                .SayToRoom(Game18NConstString.QuickMissionComplete)
                .CompleteKillAll()
                .SayToRoom(Game18NConstString.NewGoal)
                .Dialog(6136))
            .OnDialogClosed(6136, r => r.Succeed());
    }
}

return new TimeSpace29();
